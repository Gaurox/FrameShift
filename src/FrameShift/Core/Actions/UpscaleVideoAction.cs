using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FrameShift.Core.AI;
using FrameShift.Core.AI.Upscale;
using FrameShift.Core.AI.VideoUpscale;
using FrameShift.Core.FFmpeg;
using FrameShift.Core.FFprobe;
using FrameShift.Core.Helpers;
using FrameShift.Core.Progress;

namespace FrameShift.Core.Actions;

public sealed class UpscaleVideoAction : IFrameShiftAction
{
    private const string TempFramePattern = "%08d.bmp";
    private readonly FfmpegRunner _ffmpegRunner;
    private readonly FfprobeRunner _ffprobeRunner;
    private readonly ToolLocator _toolLocator;

    public UpscaleVideoAction(FfmpegRunner ffmpegRunner, FfprobeRunner ffprobeRunner, ToolLocator toolLocator)
    {
        _ffmpegRunner = ffmpegRunner;
        _ffprobeRunner = ffprobeRunner;
        _toolLocator = toolLocator;
    }

    public ActionDescriptor Descriptor { get; } = new(
        "upscale-video",
        L.Get("UpscaleVideoAction_Upscale_Video_a5fd36b8"),
        L.Get("UpscaleVideoAction_Upscales_every_video_frame_with_a_lo_dd331947"));

    public async Task<ActionExecutionResult> ExecuteAsync(ActionRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.InputPath))
            return new ActionExecutionResult(false, MediaActionMessages.InputPathRequired());
        if (!File.Exists(request.InputPath))
            return new ActionExecutionResult(false, MediaActionMessages.InputFileNotFound(request.InputPath));

        string extension = NormalizeExtension(Path.GetExtension(request.InputPath));
        if (!IsSupportedExtension(extension))
            return new ActionExecutionResult(false, MediaActionMessages.UnsupportedSourceFormat(extension, SupportedFormatsText));

        if (!UpscaleVideoSettings.TryFromOptions(request.Options, out var settings, out var settingsError) || settings is null)
            return new ActionExecutionResult(false, settingsError ?? L.Get("UpscaleVideoAction_Invalid_Upscale_Video_settings_e918d007"));

        var selectedModel = UpscaleModelCatalog.GetById(settings.ModelId);
        if (selectedModel is null || !selectedModel.RecommendedForVideo)
            return new ActionExecutionResult(false, L.Format("UpscaleVideoAction_Unknown_or_unsupported_video_upscale_c91d95c3",settings.ModelId));

        string ffmpegPath = _toolLocator.ResolveFfmpegPath();
        string ffprobePath = _toolLocator.ResolveFfprobePath();
        var probeAttempt = await _ffprobeRunner.TryProbeMediaAsync(
            ffprobePath,
            request.InputPath,
            cancellationToken).ConfigureAwait(false);
        if (probeAttempt.Probe is null)
            return new ActionExecutionResult(false, probeAttempt.ErrorMessage ?? MediaActionMessages.ProbeFailed());

        var probe = probeAttempt.Probe;
        if (!probe.HasVideo)
            return new ActionExecutionResult(false, MediaActionMessages.MissingVideoTrack());
        if (probe.VideoFrameRate is null || probe.VideoFrameRate <= 0)
            return new ActionExecutionResult(false, MediaActionMessages.InterpolateVideoFrameRateUnavailable());
        if (probe.Duration is null || probe.Duration.Value.TotalSeconds <= 0)
            return new ActionExecutionResult(false, MediaActionMessages.DurationUnavailable());
        var sourceWidth = probe.DisplayVideoWidth;
        var sourceHeight = probe.DisplayVideoHeight;
        if (sourceWidth <= 0 || sourceHeight <= 0)
            return new ActionExecutionResult(false, L.Get("UpscaleVideoAction_Video_dimensions_are_unavailable_3a3ce444"));
        if ((long)sourceWidth * sourceHeight > UpscaleFrameProcessor.MaxInputPixels)
        {
            return new ActionExecutionResult(
                false,
                L.Format("UpscaleVideoAction_Video_frame_size_0_x_1_exceeds_the_2_85cdb00d",sourceWidth,sourceHeight,UpscaleFrameProcessor.MaxInputPixels));
        }

        var target = UpscaleFrameProcessor.ResolveFinalSize(
            sourceWidth,
            sourceHeight,
            settings.Request,
            selectedModel.ScaleFactor);
        var executionModel = UpscaleModelCatalog.ResolveVideoExecutionModel(
            selectedModel,
            settings.Request,
            sourceWidth,
            sourceHeight);
        try
        {
            UpscaleFrameProcessor.ValidateOutputSize(sourceWidth, sourceHeight, settings.Request, executionModel.ScaleFactor);
        }
        catch (InvalidOperationException ex)
        {
            return new ActionExecutionResult(false, ex.Message);
        }
        string modelPath = ModelLocator.GetModelPath(executionModel);
        if (!ModelDownloader.IsModelFileValid(modelPath, executionModel, request.Logger))
        {
            return new ActionExecutionResult(
                false,
                L.Get("UpscaleVideoAction_AI_model_not_found_or_invalid_Run_Fr_f94809ad"));
        }
        if (target.Width > 8192)
        {
            string warning = L.Format("UpscaleVideoAction_Large_output_0_x_1_processing_and_en_cd1069df",target.Width,target.Height);
            request.Logger.Log($"UpscaleVideoAction: {warning}");
            request.ProgressReporter?.ReportState("processing", warning);
        }

        using var output = OutputOperation.ForFile(OutputPathHelper.GetOutputPath(request.InputPath, target.Suffix, extension));
        var outputPath = output.WorkingPath;
        string tempRoot = Path.Combine(
            Path.GetTempPath(),
            "FrameShift",
            "UpscaleVideo",
            Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
        string inputFrames = Path.Combine(tempRoot, "input");
        string outputFrames = Path.Combine(tempRoot, "output");

        using var itemCancellationSource = new CancellationTokenSource();
        using var linkedCancellationSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, itemCancellationSource.Token);
        using var monitorStopSource = new CancellationTokenSource();
        var monitorTask = MonitorCurrentItemCancellationAsync(
            request.ProgressReporter,
            request.InputPath,
            request.Logger,
            itemCancellationSource,
            monitorStopSource.Token);

        request.Logger.Log(
            $"UpscaleVideoAction: input={request.InputPath}, model={selectedModel.Id}, executionModel={executionModel.Id}, target={target.Width}x{target.Height}, fps={probe.VideoFrameRate.Value.ToString("0.###", CultureInfo.InvariantCulture)}.");

        try
        {
            bool nvencAvailable = await _ffmpegRunner.IsEncoderAvailableAsync(
                ffmpegPath,
                "h264_nvenc",
                linkedCancellationSource.Token).ConfigureAwait(false);
            var preferredPlan = BuildEncodePlan(extension, nvencAvailable);
            var cpuPlan = BuildEncodePlan(extension, false);
            var attempts = BuildEncodeAttempts(preferredPlan, cpuPlan, probe.HasAudio);

            string requestedPipeline = ConversionActionHelper.GetOption(request, ActionOptionKeys.UpscalePipeline, "auto");
            string pipelineMode = ResolvePipelineMode(requestedPipeline);
            if (pipelineMode == "rawvideo")
            {
                try
                {
                    Exception? lastRawPipelineError = null;
                    for (int attemptIndex = 0; attemptIndex < attempts.Count; attemptIndex++)
                    {
                        var attempt = attempts[attemptIndex];
                        if (attemptIndex > 0)
                        {
                            ConversionActionHelper.DeleteIfExists(outputPath);
                            request.Logger.Log($"UpscaleVideoAction: retrying rawvideo pipeline. mode={attempt.Plan.ModeLabel}, transcodeAudio={attempt.TranscodeAudio}.");
                        }

                        string status = attempt.TranscodeAudio
                            ? L.Get("UpscaleVideoAction_Upscaling_video_with_compatible_audi_576ce7d1")
                            : L.Format("UpscaleVideoAction_Upscaling_video_on_0_3215bf1d",attempt.Plan.ModeLabel);
                        request.ProgressReporter?.ReportState("processing", status);

                        var frameProgress = new Progress<(int Processed, int Total)>(value =>
                        {
                            double fraction = value.Processed / (double)Math.Max(1, value.Total);
                            int permille = 100 + (int)Math.Round(fraction * 850d, MidpointRounding.AwayFromZero);
                            string frameStatus = L.Format("UpscaleVideoAction_Upscaling_frames_0_1_e9fa11a5",value.Processed,value.Total);
                            request.ProgressReporter?.ReportProgress(permille, request.InputPath, Descriptor.DisplayName, frameStatus);
                            request.ProgressReporter?.ReportState("processing", frameStatus);
                        });

                        try
                        {
                            var rawPipeline = new UpscaleRawVideoPipeline(_ffmpegRunner, request.Logger);
                            var rawResult = await rawPipeline.RunAsync(
                                ffmpegPath,
                                request.InputPath,
                                outputPath,
                                executionModel,
                                probe,
                                settings.Request,
                                attempt.Plan.VideoCodec,
                                attempt.Plan.VideoArgs,
                                attempt.TranscodeAudio,
                                frameProgress,
                                linkedCancellationSource.Token,
                                settings.PreferCuda).ConfigureAwait(false);

                            request.Logger.Log(
                                $"UpscaleVideoAction: rawvideo complete. sourceFrames={rawResult.SourceFrameCount}, outputFrames={rawResult.OutputFrameCount}, provider={rawResult.Provider}.");
                            return ConversionActionHelper.CompleteOutput(output, request, Descriptor.DisplayName, cancellationToken);
                        }
                        catch (OperationCanceledException)
                        {
                            ConversionActionHelper.DeleteIfExists(outputPath);
                            return CanceledResult(request, cancellationToken, itemCancellationSource, CancellationScope.All);
                        }
                        catch (Exception ex)
                        {
                            ConversionActionHelper.DeleteIfExists(outputPath);
                            lastRawPipelineError = ex;
                            request.Logger.Log($"UpscaleVideoAction: rawvideo attempt failed. mode={attempt.Plan.ModeLabel}, transcodeAudio={attempt.TranscodeAudio}. {ex.Message}");
                        }
                    }

                    throw lastRawPipelineError ?? new InvalidOperationException(L.Get("UpscaleVideoAction_Rawvideo_upscale_pipeline_failed_2faf9186"));
                }
                catch (Exception ex) when (ex is not OperationCanceledException && !string.Equals(requestedPipeline, "rawvideo", StringComparison.OrdinalIgnoreCase))
                {
                    ConversionActionHelper.DeleteIfExists(outputPath);
                    request.Logger.Log($"UpscaleVideoAction: rawvideo pipeline failed in auto mode. Falling back to BMP pipeline. {ex.Message}");
                    request.ProgressReporter?.ReportState("processing", L.Get("UpscaleVideoAction_Rawvideo_pipeline_unavailable_Fallin_81fffc6a"));
                }
            }

            if (!BmpVideoDiskPreflight.TryResolveFrameCount(
                    probe.EstimatedVideoFrameCount,
                    probe.Duration.Value,
                    probe.VideoFrameRate.Value,
                    out var sourceFrameCount,
                    out var frameCountFailure))
            {
                request.Logger.Log($"UpscaleVideoAction: BMP preflight refused '{request.InputPath}'. {frameCountFailure}");
                request.ProgressReporter?.ReportState("failed", frameCountFailure);
                return FailedResult(request, frameCountFailure);
            }

            if (!BmpVideoDiskPreflight.TryEstimateUpscale(
                    sourceFrameCount,
                    sourceWidth,
                    sourceHeight,
                    target.Width,
                    target.Height,
                    new FileInfo(request.InputPath).Length,
                    out var diskRequirement,
                    out var diskEstimateFailure))
            {
                request.Logger.Log($"UpscaleVideoAction: BMP preflight refused '{request.InputPath}'. {diskEstimateFailure}");
                request.ProgressReporter?.ReportState("failed", diskEstimateFailure);
                return FailedResult(request, diskEstimateFailure);
            }

            if (!BmpVideoDiskPreflight.TryValidate(diskRequirement, tempRoot, outputPath, out var diskSpaceFailure))
            {
                request.Logger.Log($"UpscaleVideoAction: BMP preflight refused '{request.InputPath}'. {diskSpaceFailure}");
                request.ProgressReporter?.ReportState("failed", diskSpaceFailure);
                return FailedResult(request, diskSpaceFailure);
            }

            Directory.CreateDirectory(inputFrames);
            Directory.CreateDirectory(outputFrames);
            request.ProgressReporter?.ReportState("processing", L.Get("UpscaleVideoAction_Extracting_source_frames_87f89abc"));

            var extractionReporter = new MappedProgressReporter(
                request.ProgressReporter,
                20,
                150,
                L.Get("UpscaleVideoAction_Extracting_source_frames_87f89abc"));
            var extractionResult = await _ffmpegRunner.RunAsync(
                ffmpegPath,
                BuildExtractArguments(request.InputPath, Path.Combine(inputFrames, TempFramePattern), probe),
                probe.Duration,
                probe.EstimatedVideoFrameCount,
                extractionReporter,
                request.InputPath,
                Descriptor.DisplayName,
                "CPU",
                linkedCancellationSource.Token).ConfigureAwait(false);

            if (extractionResult.Canceled)
                return CanceledResult(request, cancellationToken, itemCancellationSource, extractionResult.CancellationScope);

            int extractedFrameCount = Directory.GetFiles(inputFrames, "*.bmp", SearchOption.TopDirectoryOnly).Length;
            if (extractionResult.ExitCode != 0 || extractedFrameCount == 0)
            {
                string failure = extractionResult.ExitCode != 0
                    ? ConversionActionHelper.GetFriendlyFfmpegError(extractionResult.StandardError, MediaActionMessages.FrameExtractionFailure())
                    : MediaActionMessages.FrameExtractionProducedNoFiles();
                return FailedResult(request, failure);
            }

            VideoUpscaleResult upscaleResult;
            using (var engine = new VideoUpscaleEngine(executionModel, settings.PreferCuda))
            {
                var frameProgress = new Progress<(int Processed, int Total)>(value =>
                {
                    double fraction = value.Processed / (double)Math.Max(1, value.Total);
                    int permille = 150 + (int)Math.Round(fraction * 750d, MidpointRounding.AwayFromZero);
                    string status = L.Format("UpscaleVideoAction_Upscaling_frames_0_1_e9fa11a5",value.Processed,value.Total);
                    request.ProgressReporter?.ReportProgress(permille, request.InputPath, Descriptor.DisplayName, status);
                    request.ProgressReporter?.ReportState("processing", status);
                });
                upscaleResult = await engine.ProcessAsync(
                    inputFrames,
                    outputFrames,
                    settings.Request,
                    frameProgress,
                    linkedCancellationSource.Token).ConfigureAwait(false);
            }

            request.Logger.Log(
                $"UpscaleVideoAction: frames complete. count={upscaleResult.ProcessedFrameCount}, provider={upscaleResult.Provider}.");

            FfmpegRunResult? encodeResult = null;

            for (int attemptIndex = 0; attemptIndex < attempts.Count; attemptIndex++)
            {
                var attempt = attempts[attemptIndex];
                if (attemptIndex > 0)
                {
                    ConversionActionHelper.DeleteIfExists(outputPath);
                    request.Logger.Log($"UpscaleVideoAction: retrying encode. mode={attempt.Plan.ModeLabel}, transcodeAudio={attempt.TranscodeAudio}.");
                }

                string status = attempt.TranscodeAudio
                    ? L.Get("UpscaleVideoAction_Encoding_output_with_compatible_audi_7135d28b")
                    : L.Format("UpscaleVideoAction_Encoding_output_on_0_1bee3e8b",attempt.Plan.ModeLabel);
                request.ProgressReporter?.ReportState("processing", status);
                var encodeReporter = new MappedProgressReporter(request.ProgressReporter, 900, 1000, status);
                encodeResult = await _ffmpegRunner.RunAsync(
                    ffmpegPath,
                    BuildEncodeArguments(
                        outputFrames,
                        request.InputPath,
                        outputPath,
                        probe.VideoFrameRate.Value,
                        attempt.Plan,
                        probe.HasAudio,
                        attempt.TranscodeAudio, probe),
                    probe.Duration,
                    upscaleResult.ProcessedFrameCount,
                    encodeReporter,
                    request.InputPath,
                    Descriptor.DisplayName,
                    attempt.Plan.ModeLabel,
                    linkedCancellationSource.Token).ConfigureAwait(false);

                if (encodeResult.Canceled)
                {
                    ConversionActionHelper.DeleteIfExists(outputPath);
                    return CanceledResult(request, cancellationToken, itemCancellationSource, encodeResult.CancellationScope);
                }
                if (encodeResult.ExitCode == 0 && File.Exists(outputPath))
                    break;
            }

            if (encodeResult is null || encodeResult.ExitCode != 0 || !File.Exists(outputPath))
            {
                ConversionActionHelper.DeleteIfExists(outputPath);
                string failure = ConversionActionHelper.GetFriendlyFfmpegError(
                    encodeResult?.StandardError ?? string.Empty,
                    L.Get("UpscaleVideoAction_FFmpeg_failed_while_encoding_the_ups_7b4e58d7"));
                return FailedResult(request, failure);
            }

            return ConversionActionHelper.CompleteOutput(output, request, Descriptor.DisplayName, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            ConversionActionHelper.DeleteIfExists(outputPath);
            return CanceledResult(request, cancellationToken, itemCancellationSource, CancellationScope.All);
        }
        catch (Exception ex)
        {
            ConversionActionHelper.DeleteIfExists(outputPath);
            request.Logger.Log($"UpscaleVideoAction: failed. {ex}");
            return FailedResult(request, OnnxProviderHelper.GetCleanUserMessage(ex, Descriptor.DisplayName));
        }
        finally
        {
            monitorStopSource.Cancel();
            try { await monitorTask.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            TryDeleteDirectory(tempRoot, request.Logger);
        }
    }

    internal static IReadOnlyList<string> BuildExtractArguments(string inputPath, string outputPattern, MediaProbeResult? probe = null) =>
    [
        "-hide_banner", "-loglevel", "error", "-stats_period", "0.25",
        "-progress", "pipe:1", "-nostats", "-y",
        "-i", inputPath,
        "-map", "0:v:0", "-an", "-sn", "-dn", .. AiVideoTimeline.Decode(probe), "-fps_mode", "passthrough",
        "-c:v", "bmp", outputPattern
    ];

    internal static IReadOnlyList<string> BuildEncodeArguments(
        string framesDirectory,
        string sourceVideoPath,
        string outputPath,
        double frameRate,
        VideoEncodePlan plan,
        bool hasAudio,
        bool transcodeAudio, MediaProbeResult? probe = null)
    {
        List<string> arguments =
        [
            "-hide_banner", "-loglevel", "error", "-stats_period", "0.25",
            "-progress", "pipe:1", "-nostats", "-y",
            .. AiVideoTimeline.Offset(probe),
            "-framerate", frameRate.ToString("0.#########", CultureInfo.InvariantCulture),
            "-start_number", "1", "-i", Path.Combine(framesDirectory, TempFramePattern),
            "-i", sourceVideoPath,
            "-map", "0:v:0"
        ];

        if (hasAudio)
        {
            arguments.Add("-map");
            arguments.Add("1:a?");
        }

        arguments.Add("-c:v");
        arguments.Add(plan.VideoCodec);
        arguments.AddRange(plan.VideoArgs);
        if (hasAudio)
        {
            if (transcodeAudio)
                arguments.AddRange(RifeInterpolateVideoAction.GetAudioCodecArgs(Path.GetExtension(outputPath)));
            else
            {
                arguments.Add("-c:a");
                arguments.Add("copy");
            }
        }

        arguments.AddRange(["-map", "1:s?", "-c:s", "copy"]);
        if (Path.GetExtension(outputPath).Equals(".mkv", StringComparison.OrdinalIgnoreCase))
            arguments.AddRange(["-map", "1:t?", "-c:t", "copy"]);
        arguments.AddRange(AiVideoTimeline.Output(probe));
        arguments.Add(outputPath);
        return arguments;
    }

    private static List<EncodeAttempt> BuildEncodeAttempts(
        VideoEncodePlan preferred,
        VideoEncodePlan cpu,
        bool hasAudio)
    {
        var attempts = new List<EncodeAttempt> { new(preferred, false) };
        if (!string.Equals(preferred.VideoCodec, cpu.VideoCodec, StringComparison.OrdinalIgnoreCase))
            attempts.Add(new EncodeAttempt(cpu, false));
        if (hasAudio)
            attempts.Add(new EncodeAttempt(cpu, true));
        return attempts;
    }

    internal static string ResolvePipelineMode(string requestedPipeline)
    {
        if (string.Equals(requestedPipeline, "bmp", StringComparison.OrdinalIgnoreCase))
            return "bmp";

        return "rawvideo";
    }

    private static VideoEncodePlan BuildEncodePlan(string extension, bool nvencAvailable) => extension switch
    {
        ".avi" => new VideoEncodePlan("CPU", "mpeg4", ["-q:v", "2", "-pix_fmt", "yuv420p"]),
        ".webm" => new VideoEncodePlan("CPU", "libvpx-vp9", ["-crf", "31", "-b:v", "0", "-deadline", "good", "-cpu-used", "2", "-row-mt", "1", "-pix_fmt", "yuv420p"]),
        _ when nvencAvailable => new VideoEncodePlan("GPU", "h264_nvenc", ["-preset", "p5", "-cq", "21", "-pix_fmt", "yuv420p"]),
        _ => new VideoEncodePlan("CPU", "libx264", ["-preset", "medium", "-crf", "18", "-pix_fmt", "yuv420p"])
    };

    private static ActionExecutionResult CanceledResult(
        ActionRequest request,
        CancellationToken globalToken,
        CancellationTokenSource itemSource,
        CancellationScope runnerScope)
    {
        var scope = globalToken.IsCancellationRequested
            ? CancellationScope.All
            : itemSource.IsCancellationRequested
                ? CancellationScope.CurrentItem
                : runnerScope;
        request.ProgressReporter?.ReportState("canceled", L.Get("UpscaleVideoAction_Canceled_437433cc"));
        return new ActionExecutionResult(false, MediaActionMessages.OperationCanceled(L.Get("UpscaleVideoAction_Upscale_Video_a5fd36b8")), null, true, scope);
    }

    private static ActionExecutionResult FailedResult(ActionRequest request, string message)
    {
        request.ProgressReporter?.ReportState("failed", message);
        return new ActionExecutionResult(false, message);
    }

    private static async Task MonitorCurrentItemCancellationAsync(
        IProgressReporter? reporter,
        string inputPath,
        Core.Logging.AppLogger logger,
        CancellationTokenSource itemSource,
        CancellationToken stopToken)
    {
        if (reporter is null) return;
        while (!stopToken.IsCancellationRequested && !itemSource.IsCancellationRequested)
        {
            if (reporter.IsQueueItemCancellationRequested(inputPath))
            {
                logger.Log($"UpscaleVideoAction: current-item cancellation requested for '{inputPath}'.");
                itemSource.Cancel();
                return;
            }

            try { await Task.Delay(100, stopToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { return; }
        }
    }

    private static void TryDeleteDirectory(string path, Core.Logging.AppLogger logger)
    {
        if (!Directory.Exists(path)) return;
        try { Directory.Delete(path, recursive: true); }
        catch (Exception ex) { logger.Log($"UpscaleVideoAction: could not remove temp directory '{path}': {ex.Message}"); }
    }

    private static string NormalizeExtension(string extension) =>
        string.IsNullOrWhiteSpace(extension) ? string.Empty : extension.Trim().ToLowerInvariant();

    private static bool IsSupportedExtension(string extension) =>
        extension is ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm" or ".m4v";

    private const string SupportedFormatsText = ".mp4, .mkv, .avi, .mov, .webm, .m4v";

    internal sealed record VideoEncodePlan(string ModeLabel, string VideoCodec, IReadOnlyList<string> VideoArgs);
    private sealed record EncodeAttempt(VideoEncodePlan Plan, bool TranscodeAudio);

    private sealed class MappedProgressReporter : IProgressReporter
    {
        private readonly IProgressReporter? _inner;
        private readonly int _start;
        private readonly int _end;
        private readonly string _status;

        public MappedProgressReporter(IProgressReporter? inner, int start, int end, string status)
        {
            _inner = inner;
            _start = start;
            _end = end;
            _status = status;
        }

        public bool IsCancellationRequested => _inner?.IsCancellationRequested == true;
        public bool IsQueueItemRemovalRequested(string inputPath) => _inner?.IsQueueItemRemovalRequested(inputPath) == true;
        public bool IsQueueItemCancellationRequested(string inputPath) => _inner?.IsQueueItemCancellationRequested(inputPath) == true;
        public void ReportQueue(IReadOnlyList<string> items) => _inner?.ReportQueue(items);
        public void ReportState(string state, string? message = null) => _inner?.ReportState(state, message);
        public void ReportQueueItem(string currentFile, string state, string? message = null) =>
            _inner?.ReportQueueItem(currentFile, state, message);

        public void ReportProgress(
            int progressValue,
            string? currentFile,
            string? currentAction,
            string? message,
            string? etaText = null)
        {
            int mapped = _start + (int)Math.Round(
                Math.Clamp(progressValue, 0, 1000) / 1000d * (_end - _start),
                MidpointRounding.AwayFromZero);
            _inner?.ReportProgress(mapped, currentFile, currentAction, message ?? _status, etaText);
        }
    }
}
