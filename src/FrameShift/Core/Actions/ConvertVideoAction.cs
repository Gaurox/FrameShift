using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FrameShift.Core.FFmpeg;
using FrameShift.Core.FFprobe;
using FrameShift.Core.Helpers;

namespace FrameShift.Core.Actions;

public sealed class ConvertVideoAction : IFrameShiftAction
{
    private readonly FfmpegRunner _ffmpegRunner;
    private readonly FfprobeRunner _ffprobeRunner;
    private readonly ToolLocator _toolLocator;

    public ConvertVideoAction(FfmpegRunner ffmpegRunner, FfprobeRunner ffprobeRunner, ToolLocator toolLocator)
    {
        _ffmpegRunner = ffmpegRunner;
        _ffprobeRunner = ffprobeRunner;
        _toolLocator = toolLocator;
    }

    public ActionDescriptor Descriptor { get; } = new(
        "convert-video",
        L.Get("ConvertVideoAction_Convert_Video_886b85ef"),
        L.Get("ConvertVideoAction_Converts_a_video_to_another_containe_19ebe781"));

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

        var targetId = ConversionActionHelper.GetOption(request, ActionOptionKeys.Target, "mp4").ToLowerInvariant();
        if (!VideoConversionCatalog.IsSupportedTarget(targetId))
        {
            return new ActionExecutionResult(false, MediaActionMessages.UnsupportedTargetFormat(targetId));
        }

        var profileId = ConversionActionHelper.GetOption(request, ActionOptionKeys.Profile, "universal").ToLowerInvariant();
        var target = VideoConversionCatalog.GetTargetById(targetId);
        var profile = VideoConversionCatalog.GetProfileById(profileId);

        var ffmpegPath = _toolLocator.ResolveFfmpegPath();
        var ffprobePath = _toolLocator.ResolveFfprobePath();
        var probeAttempt = await _ffprobeRunner.TryProbeMediaAsync(ffprobePath, request.InputPath, cancellationToken).ConfigureAwait(false);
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

        var nvencAvailable = await _ffmpegRunner.IsEncoderAvailableAsync(ffmpegPath, "h264_nvenc", cancellationToken).ConfigureAwait(false);

        if (profile.Id.Equals("remux", StringComparison.OrdinalIgnoreCase))
        {
            var remuxCompatibility = VideoConversionPlanner.ValidateRemuxCompatibility(target.Id, probe);
            if (!string.IsNullOrWhiteSpace(remuxCompatibility))
            {
                request.Logger.Log(remuxCompatibility);
                profile = VideoConversionCatalog.GetProfileById("universal");
            }
        }

        var plan = VideoConversionPlanner.BuildPlan(target, profile, probe, nvencAvailable);
        var cpuFallbackPlan = plan.ModeLabel.Equals("GPU", StringComparison.OrdinalIgnoreCase)
            ? VideoConversionPlanner.BuildPlan(target, profile, probe, false)
            : plan.ProfileId == "remux"
                ? VideoConversionPlanner.BuildPlan(target, VideoConversionCatalog.GetProfileById("universal"), probe, false)
                : null;
        using var output = OutputOperation.ForFile(OutputPathHelper.GetOutputPath(request.InputPath, $"_convert_{target.Id}", $".{target.Id}"));
        var outputPath = output.WorkingPath;
        var pipelineDescription = BuildPipelineDescription(plan, probe, cpuFallbackPlan is not null);

        request.Logger.Log($"Running '{Descriptor.Id}' on '{Path.GetFileName(request.InputPath)}'...");
        request.Logger.Log($"Video pipeline: {pipelineDescription}");
        request.ProgressReporter?.ReportState("processing", L.Format("ConvertVideoAction_0_on_1_e0e80297",VideoConversionPlanner.GetPreparingText(plan.ProfileId, plan.TargetId).TrimEnd('.'),plan.ModeLabel));

        if (plan.Warnings.Count > 0)
        {
            foreach (var warning in plan.Warnings)
            {
                request.Logger.Log(warning);
            }
        }

        try
        {
            var arguments = BuildArguments(
                request.InputPath,
                outputPath,
                plan,
                probe,
                probe.HasAudio,
                useHardwareDecode: plan.ModeLabel == "GPU");
            var result = await _ffmpegRunner.RunAsync(
                ffmpegPath,
                arguments,
                probe.Duration,
                probe.EstimatedVideoFrameCount,
                request.ProgressReporter,
                request.InputPath,
                Descriptor.DisplayName,
                plan.ModeLabel,
                pipelineDescription,
                cancellationToken).ConfigureAwait(false);

            if (!result.Canceled && result.ExitCode != 0 && cpuFallbackPlan is not null)
            {
                ConversionActionHelper.DeleteIfExists(outputPath);
                request.Logger.Log($"{plan.ModeLabel} conversion failed. Retrying with CPU encoding.");
                var fallbackPipelineDescription = BuildPipelineDescription(cpuFallbackPlan, probe, false);
                request.Logger.Log($"Video pipeline: {fallbackPipelineDescription}");
                request.ProgressReporter?.ReportState("processing", VideoConversionPlanner.GetPreparingText(cpuFallbackPlan.ProfileId, cpuFallbackPlan.TargetId));

                var fallbackArguments = BuildArguments(
                    request.InputPath,
                    outputPath,
                    cpuFallbackPlan,
                    probe,
                    probe.HasAudio,
                    useHardwareDecode: false);
                result = await _ffmpegRunner.RunAsync(
                    ffmpegPath,
                    fallbackArguments,
                    probe.Duration,
                    probe.EstimatedVideoFrameCount,
                    request.ProgressReporter,
                    request.InputPath,
                    Descriptor.DisplayName,
                    cpuFallbackPlan.ModeLabel,
                    fallbackPipelineDescription,
                    cancellationToken).ConfigureAwait(false);
            }

            if (result.Canceled)
            {
                ConversionActionHelper.DeleteIfExists(outputPath);
                request.ProgressReporter?.ReportState("canceled", L.Get("ConvertVideoAction_Canceled_437433cc"));
                return new ActionExecutionResult(false, MediaActionMessages.OperationCanceled(Descriptor.DisplayName), null, true, result.CancellationScope);
            }

            if (result.ExitCode != 0)
            {
                ConversionActionHelper.DeleteIfExists(outputPath);
                var failureMessage = ConversionActionHelper.GetFriendlyFfmpegError(result.StandardError, MediaActionMessages.FfmpegFailure("video"));
                request.ProgressReporter?.ReportState("failed", failureMessage);
                return new ActionExecutionResult(false, failureMessage, null, false);
            }

            return ConversionActionHelper.CompleteOutput(output, request, Descriptor.DisplayName, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            ConversionActionHelper.DeleteIfExists(outputPath);
            request.ProgressReporter?.ReportState("canceled", L.Get("ConvertVideoAction_Canceled_437433cc"));
            return new ActionExecutionResult(false, MediaActionMessages.OperationCanceled(Descriptor.DisplayName), null, true, CancellationScope.All);
        }
        catch (Exception ex)
        {
            ConversionActionHelper.DeleteIfExists(outputPath);
            var failureMessage = ConversionActionHelper.GetFriendlyExceptionMessage(ex, MediaActionMessages.Failed(Descriptor.DisplayName));
            request.ProgressReporter?.ReportState("failed", failureMessage);
            return new ActionExecutionResult(false, failureMessage);
        }
    }

    private static IReadOnlyList<string> BuildArguments(
        string inputPath,
        string outputPath,
        VideoConversionPlan plan,
        MediaProbeResult probe,
        bool hasAudio,
        bool useHardwareDecode)
    {
        var needsPadding = (probe.VideoWidth % 2 != 0 || probe.VideoHeight % 2 != 0) &&
            plan.VideoCodec is "libx264" or "h264_nvenc" or "libx265" or "hevc_nvenc";
        var deinterlace = !plan.IsRemux && probe.IsVideoInterlaced;
        useHardwareDecode &= !needsPadding && !deinterlace;
        var cuvidDecoder = useHardwareDecode ? GetCuvidDecoder(probe.VideoCodec) : null;
        var useCudaPipeline = useHardwareDecode &&
            !string.IsNullOrWhiteSpace(cuvidDecoder) &&
            IsNvencCodec(plan.VideoCodec);

        var args = new List<string>
        {
            "-hide_banner",
            "-loglevel", "error",
            "-stats_period", "0.25",
            "-progress", "pipe:1",
            "-nostats",
        };

        if (useCudaPipeline)
        {
            args.AddRange(["-hwaccel", "cuda", "-hwaccel_output_format", "cuda", "-c:v", cuvidDecoder!]);
        }
        else if (useHardwareDecode)
        {
            args.AddRange(["-hwaccel", "cuda"]);
        }

        args.AddRange(["-i", inputPath]);
        args.AddRange(plan.MapArgs);
        args.Add("-dn");
        if (useCudaPipeline)
        {
            args.AddRange(["-vf", "scale_cuda=format=yuv420p"]);
        }

        var filters = new List<string>();
        if (deinterlace) filters.Add(ConversionActionHelper.Deinterlace);
        if (needsPadding) filters.Add(ConversionActionHelper.EvenDimensionPad);
        if (filters.Count != 0) args.AddRange(["-vf", string.Join(',', filters)]);

        args.Add("-c:v");
        args.Add(plan.VideoCodec);
        args.AddRange(useCudaPipeline ? RemovePixelFormatArgs(plan.VideoArgs) : plan.VideoArgs);

        if (hasAudio && !string.IsNullOrWhiteSpace(plan.AudioCodec))
        {
            args.Add("-c:a");
            args.Add(plan.AudioCodec!);
            args.AddRange(plan.AudioArgs);
        }
        else
        {
            args.Add("-an");
        }

        if (plan.SubtitleCodecArgs.Count > 0)
        {
            args.AddRange(plan.SubtitleCodecArgs);
        }

        if (plan.GlobalArgs.Count > 0)
        {
            args.AddRange(plan.GlobalArgs);
        }

        args.Add(outputPath);
        return args;
    }

    private static string? GetCuvidDecoder(string? videoCodec)
    {
        return videoCodec?.ToLowerInvariant() switch
        {
            "av1" => "av1_cuvid",
            "h264" => "h264_cuvid",
            "hevc" => "hevc_cuvid",
            "mjpeg" => "mjpeg_cuvid",
            "mpeg1video" => "mpeg1_cuvid",
            "mpeg2video" => "mpeg2_cuvid",
            "mpeg4" => "mpeg4_cuvid",
            "vc1" => "vc1_cuvid",
            "vp8" => "vp8_cuvid",
            "vp9" => "vp9_cuvid",
            _ => null
        };
    }

    private static bool IsNvencCodec(string videoCodec)
    {
        return videoCodec.EndsWith("_nvenc", StringComparison.OrdinalIgnoreCase);
    }

    private static string BuildPipelineDescription(VideoConversionPlan plan, MediaProbeResult probe, bool preferHardwareDecode)
    {
        var stages = new List<string>();

        if (preferHardwareDecode)
        {
            var cuvidDecoder = GetCuvidDecoder(probe.VideoCodec);
            if (!string.IsNullOrWhiteSpace(cuvidDecoder) && IsNvencCodec(plan.VideoCodec))
            {
                stages.Add(cuvidDecoder);
                stages.Add("scale_cuda");
            }
            else
            {
                stages.Add(L.Get("ConvertVideoAction_cuda_decode_b5bf03e0"));
            }
        }
        else
        {
            stages.Add(L.Get("ConvertVideoAction_cpu_decode_93502ccb"));
        }

        stages.Add(plan.VideoCodec);
        return string.Join(" -> ", stages);
    }

    private static IReadOnlyList<string> RemovePixelFormatArgs(IReadOnlyList<string> args)
    {
        var filteredArgs = new List<string>();
        for (var i = 0; i < args.Count; i++)
        {
            if (string.Equals(args[i], "-pix_fmt", StringComparison.OrdinalIgnoreCase))
            {
                i++;
                continue;
            }

            filteredArgs.Add(args[i]);
        }

        return filteredArgs;
    }

}
