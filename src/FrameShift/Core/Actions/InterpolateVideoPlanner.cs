using System;
using System.Collections.Generic;
using System.Globalization;

namespace FrameShift.Core.Actions;

internal static class InterpolateVideoPlanner
{
    public static InterpolateVideoPlan BuildPlan(string extension, bool nvencAvailable)
    {
        var normalizedExtension = NormalizeExtension(extension);

        return normalizedExtension switch
        {
            ".avi" => new InterpolateVideoPlan("CPU", "mpeg4", ["-q:v", "2"]),
            ".webm" => new InterpolateVideoPlan("CPU", "libvpx-vp9", ["-crf", "31", "-b:v", "0", "-deadline", "good", "-cpu-used", "2", "-row-mt", "1"]),
            _ when nvencAvailable => new InterpolateVideoPlan("GPU", "h264_nvenc", ["-preset", "p5", "-cq", "21", "-pix_fmt", "yuv420p"]),
            _ => new InterpolateVideoPlan("CPU", "libx264", ["-preset", "medium", "-crf", "18", "-pix_fmt", "yuv420p"])
        };
    }

    public static string BuildPipelineDescription(InterpolateVideoPlan plan, double targetFps)
    {
        var fpsText = targetFps.ToString("0.###", CultureInfo.InvariantCulture);
        return L.Format("InterpolateVideoPlanner_cpu_minterpolate_0_fps_1_5f51e27a",fpsText,plan.VideoCodec);
    }

    public static IReadOnlyList<string> BuildArguments(
        string inputPath,
        string outputPath,
        InterpolateVideoSettings settings,
        InterpolateVideoPlan plan,
        double videoDurationSeconds)
    {
        var fpsCulture = settings.TargetFps.ToString("0.###", CultureInfo.InvariantCulture);

        // minterpolate needs future frames to emit the final source interval, even on a one-frame clip.
        var duration = videoDurationSeconds.ToString("0.#########", CultureInfo.InvariantCulture);
        var filter = $"tpad=stop_mode=clone:stop=2,minterpolate=fps={fpsCulture},trim=duration={duration},{ConversionActionHelper.EvenDimensionPad}";

        return
        [
            "-hide_banner",
            "-loglevel", "error",
            "-stats_period", "0.25",
            "-progress", "pipe:1",
            "-nostats",
            "-y",
            "-i", inputPath,
            "-map", "0:V:0", "-map", "0:a?", "-map", "0:s?",
            "-c:s", "copy",
            .. (System.IO.Path.GetExtension(outputPath).Equals(".mkv", StringComparison.OrdinalIgnoreCase) ? new[] { "-map", "0:t?", "-c:t", "copy" } : Array.Empty<string>()),
            "-vf", filter,
            "-c:v", plan.VideoCodec,
            .. plan.VideoArgs,
            "-c:a", "copy",
            outputPath
        ];
    }

    private static string NormalizeExtension(string extension)
    {
        return string.IsNullOrWhiteSpace(extension)
            ? string.Empty
            : extension.Trim().ToLowerInvariant();
    }
}
