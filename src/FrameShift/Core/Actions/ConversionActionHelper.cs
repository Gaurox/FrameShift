using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FrameShift.Core.FFmpeg;
using FrameShift.Core.FFprobe;
using FrameShift.Core.Helpers;

namespace FrameShift.Core.Actions;

public static class ConversionActionHelper
{
    internal const string Deinterlace = "bwdif=mode=send_field:parity=auto:deint=interlaced";
    internal static IReadOnlyList<string> ProResAlphaArguments { get; } = ["-profile:v", "4", "-pix_fmt", "yuva444p10le"];

    internal static string LastVideoPacketDuration(double seconds) =>
        FormattableString.Invariant($"setts=duration='if(eq(NEXT_PTS,NOPTS),max(1,round({seconds:0.#########}/TB-PTS)),DURATION)'");

    internal const string EvenDimensionPad = "pad=ceil(iw/2)*2:ceil(ih/2)*2";

    internal static Task<FfmpegRunResult> RunWithVideoCpuFallbackAsync(VideoConversionPlan plan,
        Func<VideoConversionPlan> buildCpuPlan, Func<VideoConversionPlan, Task<FfmpegRunResult>> run,
        OutputOperation output, ActionRequest request)
        => RunWithVideoCpuFallbackAsync(() => run(plan),
            plan.VideoCodec == "h264_nvenc" ? () => run(buildCpuPlan()) : null, output, request);

    internal static async Task<FfmpegRunResult> RunWithVideoCpuFallbackAsync(Func<Task<FfmpegRunResult>> run,
        Func<Task<FfmpegRunResult>>? retryOnCpu, OutputOperation output, ActionRequest request)
    {
        var result = await run().ConfigureAwait(false);
        if (result.ProcessTerminationConfirmed && !result.Canceled && result.ExitCode != 0 && retryOnCpu is not null)
        {
            request.Logger.Log($"NVENC video transform failed; retrying with CPU: {result.StandardError}");
            request.ProgressReporter?.ReportState("processing", L.Get("JoinVideosAction_GPU_encoding_was_unavailable_retryin_8ac764d9"));
            DeleteIfExists(output.WorkingPath);
            result = await retryOnCpu().ConfigureAwait(false);
        }

        if (!result.ProcessTerminationConfirmed)
            output.RetainForUnconfirmedProcess();
        return result;
    }

    internal static bool IsFastH264NvencCompatible(MediaProbeResult probe)
        => probe.VideoPixelFormat == "yuv420p" && !probe.IsHdrLikely && !probe.HasDisplayRotation &&
            probe.VideoWidth % 2 == 0 && probe.VideoHeight % 2 == 0 &&
            probe.VideoWidth >= 1280 && probe.VideoHeight >= 720;

    internal static bool IsH264TranscodeWorthTryingOnNvenc(MediaProbeResult probe)
    {
        // Source bitrate per pixel per frame estimates the workload for the H.264 sources
        // we benchmarked. Keep the existing path for lightweight or unknown inputs.
        var pixelsPerFrame = (long)probe.VideoWidth * probe.VideoHeight;
        return IsFastH264NvencCompatible(probe) && probe.VideoCodec == "h264" &&
            probe.Streams.Count(stream => stream.CodecType == "video") == 1 &&
            pixelsPerFrame >= 1920L * 1080 && probe.VideoFrameRate is > 0 &&
            probe.VideoBitRate >= pixelsPerFrame * probe.VideoFrameRate.Value * 0.15;
    }

    internal static string[] FastH264NvencArguments(int quality)
        => ["-preset", "p4", "-tune", "hq", "-rc", "vbr",
            "-cq", quality.ToString(CultureInfo.InvariantCulture), "-b:v", "0", "-pix_fmt", "yuv420p", "-profile:v", "high"];

    internal static ActionExecutionResult CompleteOutput(
        Helpers.OutputOperation output, ActionRequest request, string actionName, CancellationToken cancellationToken)
    {
        var publishedPath = output.Publish(cancellationToken);
        return CompletedPublishedOutput(publishedPath, request, actionName);
    }

    internal static ActionExecutionResult CompletedPublishedOutput(string publishedPath, ActionRequest request, string actionName)
    {
        // Notification failures and late cancellation cannot undo an already published file.
        try
        {
            request.Logger.Log($"Output published: {publishedPath}");
            request.ProgressReporter?.ReportProgress(1000, request.InputPath, actionName, L.Get("ConversionActionHelper_Completed_f2a24a08"));
            request.ProgressReporter?.ReportState("done", L.Get("ConversionActionHelper_Completed_f2a24a08"));
        }
        catch (Exception ex)
        {
            try { request.Logger.Log($"Output was saved; completion notification failed: {ex.Message}"); }
            catch { /* Do not lose the successful result because logging failed. */ }
        }
        return new ActionExecutionResult(true, MediaActionMessages.Completed(actionName), publishedPath);
    }

    internal static ActionExecutionResult CompleteVideoEdit(Helpers.OutputOperation output,
        ActionRequest request, string actionName, VideoConversionPlan plan, CancellationToken token)
    {
        var result = CompleteOutput(output, request, actionName, token);
        if (plan.Warnings.Count == 0) return result;
        return result with { Message = result.Message + " " + string.Join(" ", plan.Warnings) };
    }

    public static string GetOption(ActionRequest request, string key, string defaultValue)
    {
        if (request.Options is null)
        {
            return defaultValue;
        }

        foreach (var option in request.Options)
        {
            if (string.Equals(option.Key, key, StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(option.Value))
            {
                return option.Value;
            }
        }

        return defaultValue;
    }

    public static void DeleteIfExists(string path)
    {
        if (!File.Exists(path))
        {
            return;
        }

        const int maxAttempts = 10;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }

                return;
            }
            catch (IOException) when (attempt < maxAttempts)
            {
                Thread.Sleep(200);
            }
            catch (UnauthorizedAccessException) when (attempt < maxAttempts)
            {
                Thread.Sleep(200);
            }
        }
    }

    public static string GetFriendlyFfmpegError(string stderr, string fallbackMessage)
    {
        if (string.IsNullOrWhiteSpace(stderr))
        {
            return fallbackMessage;
        }

        var lower = stderr.ToLowerInvariant();
        if (lower.Contains("no space left") || lower.Contains("disk full"))
        {
            return MediaActionMessages.DiskFull();
        }

        if (lower.Contains("permission denied") || lower.Contains("access is denied") || lower.Contains("cannot open output file"))
        {
            return MediaActionMessages.OutputWriteFailed();
        }

        if (lower.Contains("invalid data found") || lower.Contains("corrupt"))
        {
            return MediaActionMessages.FileCorrupted();
        }

        if (lower.Contains("no jpeg data found in image") ||
            lower.Contains("error submitting packet to decoder") ||
            lower.Contains("cannot determine format of input") ||
            lower.Contains("decode error rate") ||
            lower.Contains("nothing was written into output file") ||
            lower.Contains("could not open encoder before eof"))
        {
            return MediaActionMessages.FileCorrupted();
        }

        if (lower.Contains("stream map") || lower.Contains("no streams to mux") || lower.Contains("does not contain any stream") || lower.Contains("cannot find a matching stream"))
        {
            return L.Get("ConversionActionHelper_The_source_file_does_not_contain_a_s_41c712e6");
        }

        if (lower.Contains("invalid channel layout") ||
            lower.Contains("error while opening encoder") ||
            lower.Contains("unsupported channel layout"))
        {
            return L.Get("ConversionActionHelper_The_selected_output_audio_settings_a_f7c77a1a");
        }

        if (lower.Contains("invalid argument") || lower.Contains("error initializing filter") || lower.Contains("failed to configure input pad"))
        {
            return L.Get("ConversionActionHelper_The_selected_output_settings_are_not_b16f9cf3");
        }

        if (lower.Contains("unsupported") || lower.Contains("not found") || lower.Contains("unknown encoder") || lower.Contains("unknown decoder"))
        {
            return MediaActionMessages.CodecUnsupported();
        }

        var lines = stderr.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return lines.Length > 0 ? string.Join(Environment.NewLine, lines.TakeLast(3)) : fallbackMessage;
    }

    public static string GetFriendlyProbeError(string stderr)
    {
        if (string.IsNullOrWhiteSpace(stderr))
        {
            return MediaActionMessages.ProbeFailed();
        }

        var lower = stderr.ToLowerInvariant();
        if (lower.Contains("invalid data found") ||
            lower.Contains("corrupt") ||
            lower.Contains("moov atom not found") ||
            lower.Contains("no jpeg data found in image") ||
            lower.Contains("unexpected eof") ||
            lower.Contains("end of file") ||
            lower.Contains("truncated") ||
            lower.Contains("could not find codec parameters"))
        {
            return MediaActionMessages.FileCorrupted();
        }

        return MediaActionMessages.ProbeFailed();
    }

    public static string GetFriendlyExceptionMessage(Exception exception, string fallbackMessage)
    {
        if (exception is OperationCanceledException)
        {
            return fallbackMessage;
        }

        if (exception is FileNotFoundException fileNotFound &&
            (Path.GetFileNameWithoutExtension(fileNotFound.FileName)?.ToLowerInvariant() is "ffmpeg" or "ffprobe" || fileNotFound.Message.Contains("Tools\\ffmpeg", StringComparison.OrdinalIgnoreCase)))
        {
            var toolName = Path.GetFileNameWithoutExtension(fileNotFound.FileName);
            if (string.IsNullOrWhiteSpace(toolName))
            {
                toolName = fileNotFound.Message.Contains("ffprobe", StringComparison.OrdinalIgnoreCase)
                    ? "ffprobe"
                    : "ffmpeg";
            }

            return MediaActionMessages.RequiredToolMissing(toolName);
        }

        if (exception is ArgumentException argumentException &&
            string.Equals(argumentException.ParamName, "inputPath", StringComparison.OrdinalIgnoreCase))
        {
            return MediaActionMessages.InputPathRequired();
        }

        if (exception is IOException ioException &&
            string.Equals(ioException.Message, MediaActionMessages.UniqueOutputPathExhaustedErrorKey, StringComparison.Ordinal))
        {
            return MediaActionMessages.UniqueOutputPathUnavailable();
        }

        if (exception is Win32Exception win32Exception &&
            win32Exception.NativeErrorCode == 112)
        {
            return MediaActionMessages.DiskFull();
        }

        return string.IsNullOrWhiteSpace(exception.Message)
            ? fallbackMessage
            : exception.Message;
    }
}
