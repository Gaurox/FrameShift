using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FrameShift.Core.AI.VideoInterpolation;
using FrameShift.Core.FFmpeg;
using FrameShift.Core.FFprobe;
using FrameShift.Core.Helpers;

namespace FrameShift.Core.Actions;

public sealed class RifeInterpolateVideoAction : IFrameShiftAction
{
    private const string TempFrameExtension = ".bmp";
    private const string TempFramePattern = "%08d.bmp";
    private const int FallbackSampleRate = 44100;

    private readonly FfmpegRunner _ffmpegRunner;
    private readonly FfprobeRunner _ffprobeRunner;
    private readonly ToolLocator _toolLocator;

    public RifeInterpolateVideoAction(FfmpegRunner ffmpegRunner, FfprobeRunner ffprobeRunner, ToolLocator toolLocator)
    {
        _ffmpegRunner = ffmpegRunner;
        _ffprobeRunner = ffprobeRunner;
        _toolLocator = toolLocator;
    }

    public ActionDescriptor Descriptor { get; } = new(
        "interpolate-video-rife",
        L.Get("RifeInterpolateVideoAction_Interpolate_Video_RIFE_ff20b6fe"),
        L.Get("RifeInterpolateVideoAction_Interpolates_video_frames_with_the_R_f97264ac"));

    public async Task<ActionExecutionResult> ExecuteAsync(ActionRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.InputPath))
        {
            return new ActionExecutionResult(false, MediaActionMessages.InputPathRequired());
        }

        if (!File.Exists(request.InputPath))
        {
            return new ActionExecutionResult(false, MediaActionMessages.InputFileNotFound(request.InputPath));
        }

        var sourceExtension = NormalizeExtension(Path.GetExtension(request.InputPath));
        if (!IsSupportedExtension(sourceExtension))
        {
            return new ActionExecutionResult(false, MediaActionMessages.UnsupportedSourceFormat(
                sourceExtension, GetSupportedFormatsText()));
        }

        if (!RifeInterpolateVideoSettings.TryFromOptions(request.Options, out var settings, out var settingsError) || settings is null)
        {
            return new ActionExecutionResult(false, settingsError ?? MediaActionMessages.RifeInterpolateVideoSettingsMissing());
        }

        var model = RifeModelCatalog.GetById(settings.ModelId);
        if (model is null)
        {
            return new ActionExecutionResult(false, MediaActionMessages.RifeInterpolateVideoModelMissing());
        }

        if (Array.IndexOf(model.SupportedMultipliers, settings.TargetMultiplier) < 0)
        {
            return new ActionExecutionResult(false, MediaActionMessages.RifeInterpolateVideoSettingsInvalid());
        }

        var modelPath = RifeModelLocator.GetModelPath(model);
        if (!RifeModelDownloader.IsModelFileValid(modelPath, model))
        {
            return new ActionExecutionResult(
                false,
                L.Format("RifeInterpolateVideoAction_AI_model_not_found_or_invalid_Run_Fr_fe859d18",Descriptor.Id));
        }

        var ffmpegPath = _toolLocator.ResolveFfmpegPath();
        var ffprobePath = _toolLocator.ResolveFfprobePath();

        var probeAttempt = await _ffprobeRunner.TryProbeMediaAsync(ffprobePath, request.InputPath, cancellationToken, includeChapters: true).ConfigureAwait(false);
        if (probeAttempt.Probe is null)
        {
            var probeError = probeAttempt.ErrorMessage ?? MediaActionMessages.ProbeFailed();
            request.ProgressReporter?.ReportState("failed", probeError);
            return new ActionExecutionResult(false, probeError);
        }

        var probe = probeAttempt.Probe;
        if (!probe.HasVideo)
        {
            request.ProgressReporter?.ReportState("failed", MediaActionMessages.MissingVideoTrack());
            return new ActionExecutionResult(false, MediaActionMessages.MissingVideoTrack());
        }

        if (probe.VideoFrameRate is null || probe.VideoFrameRate <= 0)
        {
            request.ProgressReporter?.ReportState("failed", MediaActionMessages.InterpolateVideoFrameRateUnavailable());
            return new ActionExecutionResult(false, MediaActionMessages.InterpolateVideoFrameRateUnavailable());
        }

        if (probe.Duration is null || probe.Duration.Value.TotalSeconds <= 0)
        {
            request.ProgressReporter?.ReportState("failed", MediaActionMessages.DurationUnavailable());
            return new ActionExecutionResult(false, MediaActionMessages.DurationUnavailable());
        }

        using var output = OutputOperation.ForFile(OutputPathHelper.GetOutputPath(request.InputPath, settings.OutputSuffix, sourceExtension));
        var outputPath = output.WorkingPath;
        var requestedPipeline = ConversionActionHelper.GetOption(request, ActionOptionKeys.InterpolatePipeline, "auto");
        var tempRoot = Path.Combine(
            Path.GetTempPath(),
            "FrameShift",
            "RifeInterpolation",
            Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture));
        var extractedFramesDirectory = Path.Combine(tempRoot, "input");
        var interpolationWorkingDirectory = Path.Combine(tempRoot, "passes");
        var metrics = new RifePerformanceMetrics
        {
            TempFrameFormat = "BMP",
            CropMode = "Implicit crop during tensor -> image conversion",
            TempFrameExtension = TempFrameExtension,
            PipelineDescription = "Video -> FFmpeg BMP extraction on disk -> ImageSharp frame reads -> float tensors -> ONNX -> ImageSharp output image -> BMP output frames on disk -> FFmpeg reconstruction"
        };
        var totalStopwatch = Stopwatch.StartNew();

        request.Logger.Log($"Running '{Descriptor.Id}' on '{Path.GetFileName(request.InputPath)}'...");
        request.Logger.Log($"RIFE model: {model.DisplayName}");
        request.Logger.Log($"Target multiplier: x{settings.TargetMultiplier}");
        request.Logger.Log($"Playback mode divisor: x{settings.PlaybackDivisor}");
        request.Logger.Log($"Slow motion audio: preserveAudio={settings.PreservesAudio}, keepPitch={settings.KeepPitch}");
        request.Logger.Log($"Requested pipeline: {requestedPipeline}");

        try
        {
            var nvencAvailable = await _ffmpegRunner.IsEncoderAvailableAsync(ffmpegPath, "h264_nvenc", cancellationToken).ConfigureAwait(false);
            var encodePlan = BuildEncodePlan(sourceExtension, nvencAvailable && probe.DisplayVideoWidth >= 160 && probe.DisplayVideoHeight >= 96);

            var chaptersPath = settings.IsSlowMotion
                ? await VideoChapterMetadata.WriteAsync(output.WorkspacePath, probe.Chapters, probe.FormatStartSeconds,
                    probe.FormatStartSeconds + probe.Duration!.Value.TotalSeconds, 1d / settings.PlaybackDivisor, cancellationToken).ConfigureAwait(false)
                : null;
            var pipelineMode = ResolvePipelineMode(requestedPipeline, settings.TargetMultiplier);
            if (pipelineMode == "rawvideo")
            {
                try
                {
                    request.ProgressReporter?.ReportProgress(100, request.InputPath, Descriptor.DisplayName, L.Get("RifeInterpolateVideoAction_Starting_rawvideo_RIFE_pipeline_9702d9c7"));
                    request.ProgressReporter?.ReportState("processing", L.Get("RifeInterpolateVideoAction_Starting_rawvideo_RIFE_pipeline_9702d9c7"));

                    var rawProgress = new Progress<(int Processed, int Total)>(p =>
                    {
                        var fraction = Math.Clamp(p.Processed / (double)Math.Max(1, p.Total), 0d, 1d);
                        var permille = 100 + (int)Math.Round(fraction * 900d);
                        request.ProgressReporter?.ReportProgress(permille, request.InputPath, Descriptor.DisplayName,
                            L.Format("RifeInterpolateVideoAction_Interpolating_frames_0_1_c8009673",p.Processed,p.Total));
                        request.ProgressReporter?.ReportState("processing", L.Format("RifeInterpolateVideoAction_Interpolating_frames_0_1_c8009673",p.Processed,p.Total));
                    });

                    var rawPipeline = new RifeRawVideoPipeline(_ffmpegRunner, request.Logger);
                    var rawResult = await rawPipeline.RunAsync(
                        ffmpegPath,
                        ffprobePath,
                        request.InputPath,
                        outputPath,
                        modelPath,
                        probe,
                        settings,
                        probe.HasAudio,
                        probe.PrimaryAudioSampleRate > 0 ? probe.PrimaryAudioSampleRate : FallbackSampleRate,
                        encodePlan.ModeLabel,
                        encodePlan.VideoCodec,
                        encodePlan.VideoArgs,
                        rawProgress,
                        cancellationToken, chaptersPath).ConfigureAwait(false);

                    request.Logger.Log(rawResult.Report);
                    WritePerformanceReport(rawResult.Report, "RifeRawVideoPerformanceReport_latest.txt");
                    return ConversionActionHelper.CompleteOutput(output, request, Descriptor.DisplayName, cancellationToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException && !string.Equals(requestedPipeline, "rawvideo", StringComparison.OrdinalIgnoreCase))
                {
                    ConversionActionHelper.DeleteIfExists(outputPath);
                    request.Logger.Log($"Rawvideo pipeline failed in auto mode. Falling back to BMP pipeline. {ex.Message}");
                    request.ProgressReporter?.ReportState("processing", L.Get("RifeInterpolateVideoAction_Rawvideo_pipeline_unavailable_Fallin_dd208cb3"));
                }
            }

            if (!BmpVideoDiskPreflight.TryResolveFrameCount(
                    probe.EstimatedVideoFrameCount,
                    probe.Duration.Value,
                    probe.VideoFrameRate.Value,
                    out var sourceFrameCount,
                    out var frameCountFailure))
            {
                request.Logger.Log($"RifeInterpolateVideoAction: BMP preflight refused '{request.InputPath}'. {frameCountFailure}");
                request.ProgressReporter?.ReportState("failed", frameCountFailure);
                return new ActionExecutionResult(false, frameCountFailure);
            }

            if (!BmpVideoDiskPreflight.TryEstimateRife(
                    sourceFrameCount,
                    probe.DisplayVideoWidth,
                    probe.DisplayVideoHeight,
                    settings.TargetMultiplier,
                    new FileInfo(request.InputPath).Length,
                    out var diskRequirement,
                    out var diskEstimateFailure))
            {
                request.Logger.Log($"RifeInterpolateVideoAction: BMP preflight refused '{request.InputPath}'. {diskEstimateFailure}");
                request.ProgressReporter?.ReportState("failed", diskEstimateFailure);
                return new ActionExecutionResult(false, diskEstimateFailure);
            }

            if (!BmpVideoDiskPreflight.TryValidate(diskRequirement, tempRoot, outputPath, out var diskSpaceFailure))
            {
                request.Logger.Log($"RifeInterpolateVideoAction: BMP preflight refused '{request.InputPath}'. {diskSpaceFailure}");
                request.ProgressReporter?.ReportState("failed", diskSpaceFailure);
                return new ActionExecutionResult(false, diskSpaceFailure);
            }

            Directory.CreateDirectory(extractedFramesDirectory);
            Directory.CreateDirectory(interpolationWorkingDirectory);

            request.ProgressReporter?.ReportProgress(20, request.InputPath, Descriptor.DisplayName, L.Get("RifeInterpolateVideoAction_Extracting_source_frames_87f89abc"));
            request.ProgressReporter?.ReportState("processing", L.Get("RifeInterpolateVideoAction_Extracting_source_frames_87f89abc"));

            var extractArguments = BuildExtractArguments(request.InputPath, Path.Combine(extractedFramesDirectory, TempFramePattern), probe);
            var extractionStopwatch = Stopwatch.StartNew();
            var extractionResult = await _ffmpegRunner.RunAsync(
                ffmpegPath,
                extractArguments,
                probe.Duration,
                probe.EstimatedVideoFrameCount,
                null,
                request.InputPath,
                Descriptor.DisplayName,
                "CPU",
                cancellationToken).ConfigureAwait(false);
            extractionStopwatch.Stop();
            metrics.AddExtraction(extractionStopwatch.Elapsed);

            if (extractionResult.Canceled)
            {
                request.ProgressReporter?.ReportState("canceled", L.Get("RifeInterpolateVideoAction_Canceled_437433cc"));
                return new ActionExecutionResult(false, MediaActionMessages.OperationCanceled(Descriptor.DisplayName), null, true, extractionResult.CancellationScope);
            }

            var extractedFrameCount = Directory.GetFiles(extractedFramesDirectory, $"*{TempFrameExtension}", SearchOption.TopDirectoryOnly).Length;
            if (extractionResult.ExitCode != 0 || extractedFrameCount == 0)
            {
                var failureMessage = extractionResult.ExitCode != 0
                    ? ConversionActionHelper.GetFriendlyFfmpegError(extractionResult.StandardError, MediaActionMessages.FrameExtractionFailure())
                    : MediaActionMessages.FrameExtractionProducedNoFiles();
                request.ProgressReporter?.ReportState("failed", failureMessage);
                return new ActionExecutionResult(false, failureMessage);
            }

            request.ProgressReporter?.ReportProgress(120, request.InputPath, Descriptor.DisplayName, L.Get("RifeInterpolateVideoAction_Loading_AI_model_02e72081"));
            request.ProgressReporter?.ReportState("processing", L.Get("RifeInterpolateVideoAction_Loading_AI_model_02e72081"));
            metrics.SetExtractedFrames(extractedFramesDirectory);

            int encodedFrameCount;
            string finalFramesDirectory;
            string provider;
            using (var engine = new RifeFrameInterpolationEngine(modelPath, metrics))
            {
                encodedFrameCount = await Task.Run(() =>
                {
                    return engine.InterpolateMultiplePassesAsync(
                        extractedFramesDirectory,
                        interpolationWorkingDirectory,
                        settings.TargetMultiplier,
                        new Progress<RifeInterpolationProgress>(progress =>
                        {
                            var totalPairs = Math.Max(1, progress.TotalPairs);
                            var totalPasses = Math.Max(1, progress.PassCount);
                            var completedPasses = Math.Clamp(progress.PassIndex - 1, 0, totalPasses - 1);
                            var passFraction = Math.Clamp(progress.ProcessedPairs / (double)totalPairs, 0d, 1d);
                            var overallFraction = Math.Clamp((completedPasses + passFraction) / totalPasses, 0d, 1d);
                            var permille = 150 + (int)Math.Round(overallFraction * 700d, MidpointRounding.AwayFromZero);
                            request.ProgressReporter?.ReportProgress(
                                permille,
                                request.InputPath,
                                Descriptor.DisplayName,
                                progress.Status);
                            request.ProgressReporter?.ReportState("processing", progress.Status);
                        }),
                        cancellationToken);
                }, cancellationToken).ConfigureAwait(false);

                provider = engine.Provider;
                finalFramesDirectory = Path.Combine(
                    interpolationWorkingDirectory,
                    $"pass_{(int)Math.Round(Math.Log2(settings.TargetMultiplier)):00}");
            }
            metrics.SetEncodedFrames(finalFramesDirectory);
            if (metrics.PaddedWidth > 0 && metrics.PaddedHeight > 0)
            {
                var approxTensorBytes = 3L * 3L * metrics.PaddedWidth * metrics.PaddedHeight * sizeof(float);
                metrics.VramApproximationText = $"{(approxTensorBytes / (1024d * 1024d)).ToString("0.00", CultureInfo.InvariantCulture)} MB minimum tensor footprint";
            }

            request.Logger.Log($"RIFE interpolation completed. provider={provider}, extractedFrameCount={extractedFrameCount}, outputFrameCount={encodedFrameCount}.");

            var targetFps = settings.GetOutputFrameRate(probe.VideoFrameRate.Value);
            request.Logger.Log($"Output FPS: {targetFps.ToString("0.#########", CultureInfo.InvariantCulture)}");
            request.Logger.Log(settings.PreservesAudio
                ? "Audio mode: copy original audio."
                : "Audio mode: remove audio for slow motion output.");
            var fallbackPlan = encodePlan.ModeLabel.Equals("GPU", StringComparison.OrdinalIgnoreCase)
                ? BuildEncodePlan(sourceExtension, false)
                : null;

            request.ProgressReporter?.ReportProgress(900, request.InputPath, Descriptor.DisplayName, L.Format("RifeInterpolateVideoAction_Encoding_output_on_0_b7ca56a6",encodePlan.ModeLabel));
            request.ProgressReporter?.ReportState("processing", L.Format("RifeInterpolateVideoAction_Encoding_output_on_0_b7ca56a6",encodePlan.ModeLabel));

            var encodeArguments = BuildEncodeArguments(
                finalFramesDirectory,
                request.InputPath,
                outputPath,
                targetFps,
                encodePlan,
                probe.HasAudio,
                settings,
                probe.PrimaryAudioSampleRate > 0 ? probe.PrimaryAudioSampleRate : FallbackSampleRate, probe, chaptersPath);
            var reconstructionStopwatch = Stopwatch.StartNew();
            var encodeResult = await _ffmpegRunner.RunAsync(
                ffmpegPath,
                encodeArguments,
                probe.Duration,
                encodedFrameCount,
                null,
                request.InputPath,
                Descriptor.DisplayName,
                encodePlan.ModeLabel,
                cancellationToken).ConfigureAwait(false);
            reconstructionStopwatch.Stop();
            metrics.AddReconstruction(reconstructionStopwatch.Elapsed);

            if (!encodeResult.Canceled && encodeResult.ExitCode != 0 && fallbackPlan is not null)
            {
                ConversionActionHelper.DeleteIfExists(outputPath);
                request.Logger.Log("RIFE encode path failed on GPU. Retrying with CPU fallback.");
                request.ProgressReporter?.ReportState("processing", L.Get("RifeInterpolateVideoAction_GPU_unavailable_Retrying_encode_on_C_9e1025c4"));

                var fallbackArguments = BuildEncodeArguments(
                    finalFramesDirectory,
                    request.InputPath,
                    outputPath,
                    targetFps,
                    fallbackPlan,
                    probe.HasAudio,
                    settings,
                    probe.PrimaryAudioSampleRate > 0 ? probe.PrimaryAudioSampleRate : FallbackSampleRate, probe, chaptersPath);
                reconstructionStopwatch = Stopwatch.StartNew();
                encodeResult = await _ffmpegRunner.RunAsync(
                    ffmpegPath,
                    fallbackArguments,
                    probe.Duration,
                    encodedFrameCount,
                    null,
                    request.InputPath,
                    Descriptor.DisplayName,
                    fallbackPlan.ModeLabel,
                    cancellationToken).ConfigureAwait(false);
                reconstructionStopwatch.Stop();
                metrics.AddReconstruction(reconstructionStopwatch.Elapsed);
            }

            if (encodeResult.Canceled)
            {
                ConversionActionHelper.DeleteIfExists(outputPath);
                request.ProgressReporter?.ReportState("canceled", L.Get("RifeInterpolateVideoAction_Canceled_437433cc"));
                return new ActionExecutionResult(false, MediaActionMessages.OperationCanceled(Descriptor.DisplayName), null, true, encodeResult.CancellationScope);
            }

            if (encodeResult.ExitCode != 0 || !File.Exists(outputPath))
            {
                ConversionActionHelper.DeleteIfExists(outputPath);
                var failureMessage = ConversionActionHelper.GetFriendlyFfmpegError(encodeResult.StandardError, L.Get("RifeInterpolateVideoAction_FFmpeg_failed_while_encoding_the_RIF_464a9c81"));
                request.ProgressReporter?.ReportState("failed", failureMessage);
                return new ActionExecutionResult(false, failureMessage);
            }

            totalStopwatch.Stop();
            metrics.CompleteTotal(totalStopwatch);
            var report = metrics.BuildReport();
            request.Logger.Log(report);
            WritePerformanceReport(report, "RifePerformanceReport_latest.txt");
            return ConversionActionHelper.CompleteOutput(output, request, Descriptor.DisplayName, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            ConversionActionHelper.DeleteIfExists(outputPath);
            request.ProgressReporter?.ReportState("canceled", L.Get("RifeInterpolateVideoAction_Canceled_437433cc"));
            return new ActionExecutionResult(false, MediaActionMessages.OperationCanceled(Descriptor.DisplayName), null, true, CancellationScope.All);
        }
        catch (Exception ex)
        {
            ConversionActionHelper.DeleteIfExists(outputPath);
            if (totalStopwatch.IsRunning)
            {
                totalStopwatch.Stop();
                metrics.CompleteTotal(totalStopwatch);
                var report = metrics.BuildReport();
                request.Logger.Log(report);
                WritePerformanceReport(report, "RifePerformanceReport_latest.txt");
            }
            var failureMessage = ConversionActionHelper.GetFriendlyExceptionMessage(ex, MediaActionMessages.Failed(Descriptor.DisplayName));
            request.ProgressReporter?.ReportState("failed", failureMessage);
            return new ActionExecutionResult(false, failureMessage);
        }
        finally
        {
            TryDeleteDirectory(tempRoot, request.Logger);
        }
    }

    private static void WritePerformanceReport(string report, string fileName)
    {
        try
        {
            var logDirectory = Path.GetDirectoryName(Core.Logging.AppLogger.LogPath);
            if (string.IsNullOrWhiteSpace(logDirectory))
            {
                return;
            }

            Directory.CreateDirectory(logDirectory);
            var reportPath = Path.Combine(logDirectory, fileName);
            File.WriteAllText(reportPath, report);
        }
        catch
        {
        }
    }

    internal static IReadOnlyList<string> BuildExtractArguments(string inputPath, string outputPattern, MediaProbeResult? probe = null)
    {
        return
        [
            "-hide_banner",
            "-loglevel", "error",
            "-stats_period", "0.25",
            "-progress", "pipe:1",
            "-nostats",
            "-y",
            "-i", inputPath,
            "-map", "0:v:0",
            "-an",
            "-sn",
            "-dn",
            .. AiVideoTimeline.Decode(probe), "-fps_mode", "passthrough",
            "-c:v", "bmp",
            outputPattern
        ];
    }

    internal static IReadOnlyList<string> BuildEncodeArguments(
        string interpolatedFramesDirectory,
        string sourceVideoPath,
        string outputPath,
        double targetFps,
        RifeEncodePlan plan,
        bool hasAudio,
        RifeInterpolateVideoSettings settings,
        int sampleRate, MediaProbeResult? probe = null, string? chaptersPath = null)
    {
        List<string> arguments =
        [
            "-hide_banner", "-loglevel", "error", "-nostats", "-y",
            .. AiVideoTimeline.Offset(probe, settings.PlaybackDivisor),
            "-stats_period", "0.25", "-progress", "pipe:1",
            "-framerate", targetFps.ToString("0.#########", CultureInfo.InvariantCulture),
            "-start_number", "1", "-i", Path.Combine(interpolatedFramesDirectory, TempFramePattern),
            "-i", sourceVideoPath,
            .. (chaptersPath is null ? Array.Empty<string>() : new[] { "-f", "ffmetadata", "-i", chaptersPath, "-map_chapters", "2" }),
            "-map", "0:v:0",
            "-c:v", plan.VideoCodec, .. plan.VideoArgs,
            .. AiVideoTimeline.Output(probe, settings.TargetMultiplier - 1)
        ];
        AddAuxiliaryStreams(arguments, outputPath, hasAudio, settings, sampleRate, probe);
        arguments.Add(outputPath);
        return arguments;
    }

    internal static void AddAuxiliaryStreams(List<string> args, string outputPath, bool hasAudio,
        RifeInterpolateVideoSettings settings, int sampleRate, MediaProbeResult? probe)
    {
        if (hasAudio && settings.PreservesAudio)
        {
            args.AddRange(["-map", "1:a?"]);
            if (settings.IsSlowMotion)
            {
                var tracks = probe?.Streams.Where(stream => stream.CodecType == "audio").ToArray() ?? [];
                var speed = new ChangeSpeedSettings(1d / settings.PlaybackDivisor, settings.KeepPitch);
                for (int index = 0; index < Math.Max(1, tracks.Length); index++)
                {
                    var rate = index < tracks.Length && tracks[index].SampleRate > 0 ? tracks[index].SampleRate : sampleRate;
                    var delay = index < tracks.Length ? ChangeVideoSpeedAction.AudioDelay(tracks[index], probe!.FormatStartSeconds) : 0;
                    args.AddRange([$"-filter:a:{index}", ChangeVideoSpeedAction.BuildAudioFilter(rate, speed, delay)]);
                }
                args.AddRange(GetAudioCodecArgs(Path.GetExtension(outputPath)));
            }
            else args.AddRange(["-c:a", "copy"]);
        }
        args.AddRange(["-map", "1:s?", "-c:s", "copy"]);
        if (settings.IsSlowMotion && probe?.HasSubtitles == true)
        {
            var scale = settings.PlaybackDivisor;
            args.AddRange(["-bsf:s", $"setts=pts=PTS*{scale}:dts=DTS*{scale}:duration=DURATION*{scale}"]);
        }
        if (Path.GetExtension(outputPath).Equals(".mkv", StringComparison.OrdinalIgnoreCase))
            args.AddRange(["-map", "1:t?", "-c:t", "copy"]);
    }

    internal static IReadOnlyList<string> GetAudioCodecArgs(string extension)
    {
        return NormalizeExtension(extension) switch
        {
            ".webm" => ["-c:a", "libopus", "-b:a", "160k"],
            ".avi" => ["-c:a", "libmp3lame", "-b:a", "192k"],
            _ => ["-c:a", "aac", "-b:a", "192k"]
        };
    }

    private static RifeEncodePlan BuildEncodePlan(string extension, bool nvencAvailable)
    {
        return extension switch
        {
            ".avi" => new RifeEncodePlan("CPU", "mpeg4", ["-q:v", "2"]),
            ".webm" => new RifeEncodePlan("CPU", "libvpx-vp9", ["-crf", "31", "-b:v", "0", "-deadline", "good", "-cpu-used", "2", "-row-mt", "1"]),
            _ when nvencAvailable => new RifeEncodePlan("GPU", "h264_nvenc", ["-preset", "p5", "-cq", "21", "-pix_fmt", "yuv420p"]),
            _ => new RifeEncodePlan("CPU", "libx264", ["-preset", "medium", "-crf", "18", "-pix_fmt", "yuv420p"])
        };
    }

    private static string NormalizeExtension(string extension)
    {
        return string.IsNullOrWhiteSpace(extension)
            ? string.Empty
            : extension.Trim().ToLowerInvariant();
    }

    private static bool IsSupportedExtension(string extension)
    {
        return extension is ".mp4" or ".mkv" or ".avi" or ".mov" or ".webm" or ".m4v";
    }

    private static string GetSupportedFormatsText()
    {
        return ".mp4, .mkv, .avi, .mov, .webm, .m4v";
    }

    private static void TryDeleteDirectory(string path, Core.Logging.AppLogger logger)
    {
        if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
        {
            return;
        }

        try
        {
            Directory.Delete(path, recursive: true);
        }
        catch (Exception ex)
        {
            logger.Log($"RIFE interpolation cleanup could not remove directory '{path}': {ex}");
        }
    }

    internal sealed record RifeEncodePlan(string ModeLabel, string VideoCodec, IReadOnlyList<string> VideoArgs);

    internal static string ResolvePipelineMode(string requestedPipeline, int targetMultiplier)
    {
        if (string.Equals(requestedPipeline, "bmp", StringComparison.OrdinalIgnoreCase))
        {
            return "bmp";
        }

        if (string.Equals(requestedPipeline, "rawvideo", StringComparison.OrdinalIgnoreCase))
        {
            return targetMultiplier == 2 ? "rawvideo" : "bmp";
        }

        return targetMultiplier == 2 ? "rawvideo" : "bmp";
    }
}
