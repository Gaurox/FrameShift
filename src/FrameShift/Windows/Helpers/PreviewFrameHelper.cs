using System;
using System.Drawing;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FrameShift.Core.FFmpeg;

namespace FrameShift.Windows.Helpers;

public static class PreviewFrameHelper
{
    private const int AnimatedPreviewFps = 12;
    private const int AnimatedPreviewMaxDimension = 960;

    internal static async Task<Bitmap> CaptureNativeFrameAsync(string executable, FfmpegRunner runner, string source,
        FrameShift.Core.FFprobe.MediaProbeResult probe, FrameShift.Core.Actions.VideoLoopTimestamp frame, CancellationToken token,
        bool useLoopColorPolicy = true)
    {
        var file = Path.Combine(Path.GetTempPath(), $"frameshift_preview_{Guid.NewGuid():N}.png");
        try
        {
            var color = useLoopColorPolicy ? FrameShift.Core.Actions.VideoLoopColorPolicy.Evaluate(probe) : null;
            if (color is not null)
                await color.RequireAvailableAsync(runner, executable, token).ConfigureAwait(false);
            // A missing timestamp must end the search as soon as decoding passes it.
            var filter = FormattableString.Invariant($"trim=start_pts={frame.Pts}:end_pts={checked(frame.Pts + 1)}");
            var args = new List<string> { "-hide_banner", "-loglevel", "error", "-progress", "pipe:1", "-nostats", "-y",
                "-threads", "2", "-filter_threads", "1",
                "-ss", FrameShift.Core.Actions.VideoLoopFrameReader.Number(Math.Max(0, frame.Seconds - probe.FormatStartSeconds - 0.1)),
                "-copyts", "-i", source, "-map", "0:V:0", "-an", "-sn", "-dn", "-vf",
                filter + (color?.ConvertsToSdr == true ? "," + color.Filter : ""),
                "-frames:v", "1", "-fps_mode", "passthrough", file };
            var result = await runner.RunAsync(executable, args, null, null, source, L.Get("Loop_NativeCapture"), "CPU", token).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if (result.Canceled) throw new OperationCanceledException(token);
            if (result.ExitCode != 0 || !result.ProcessTerminationConfirmed || !File.Exists(file))
                throw new InvalidOperationException(FrameShift.Core.Actions.MediaActionMessages.PreviewGenerationFailed());
            using var stream = File.OpenRead(file);
            using var image = Image.FromStream(stream, false, false);
            return new Bitmap(image);
        }
        finally { FrameShift.Core.Actions.ConversionActionHelper.DeleteIfExists(file); }
    }

    public static async Task<Bitmap> CaptureFrameAsync(
        string ffmpegPath,
        FfmpegRunner ffmpegRunner,
        string inputPath,
        double seconds,
        string currentAction,
        CancellationToken cancellationToken,
        bool useFirstVideoStream = false)
    {
        return await CaptureFrameAsync(
            ffmpegPath,
            ffmpegRunner,
            inputPath,
            seconds,
            currentAction,
            null,
            cancellationToken, useFirstVideoStream).ConfigureAwait(false);
    }

    public static async Task<Bitmap> CaptureFrameAsync(
        string ffmpegPath,
        FfmpegRunner ffmpegRunner,
        string inputPath,
        double seconds,
        string currentAction,
        string? videoFilter,
        CancellationToken cancellationToken,
        bool useFirstVideoStream = false)
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"frameshift_preview_{Guid.NewGuid():N}.png");

        try
        {
            var arguments = new System.Collections.Generic.List<string>
            {
                "-hide_banner",
                "-loglevel", "error",
                "-y",
                "-ss", Math.Max(0.0, seconds).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
            };
            if (Path.GetExtension(inputPath).Equals(".webp", StringComparison.OrdinalIgnoreCase))
                arguments.AddRange(["-f", "image2", "-pattern_type", "none"]);
            arguments.AddRange(["-i", inputPath]);

            if (useFirstVideoStream)
                arguments.AddRange(["-map", "0:V:0"]);

            if (!string.IsNullOrWhiteSpace(videoFilter))
            {
                arguments.AddRange(["-vf", videoFilter]);
            }

            arguments.AddRange(["-frames:v", "1", tempPath]);

            var result = await ffmpegRunner.RunAsync(
                ffmpegPath,
                arguments,
                null,
                null,
                inputPath,
                currentAction,
                "CPU",
                cancellationToken).ConfigureAwait(false);

            if (cancellationToken.IsCancellationRequested || result.Canceled)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            if (result.ExitCode != 0 || !File.Exists(tempPath))
            {
                throw new InvalidOperationException(FrameShift.Core.Actions.MediaActionMessages.PreviewGenerationFailed());
            }

            using var stream = File.OpenRead(tempPath);
            using var image = Image.FromStream(stream, false, false);
            return new Bitmap(image);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                }
            }
        }
    }

    public static async Task<string> CreateAnimatedGifAsync(
        string ffmpegPath,
        FfmpegRunner ffmpegRunner,
        string inputPath,
        string currentAction,
        CancellationToken cancellationToken)
    {
        var tempPath = Path.Combine(Path.GetTempPath(), $"frameshift_preview_{Guid.NewGuid():N}.gif");

        try
        {
            var arguments = new List<string>
            {
                "-hide_banner",
                "-loglevel", "error",
                "-y",
                "-i", inputPath,
                "-vf", BuildAnimatedPreviewGifFilter(),
                "-loop", "0",
                tempPath
            };

            var result = await ffmpegRunner.RunAsync(
                ffmpegPath,
                arguments,
                null,
                null,
                inputPath,
                currentAction,
                "CPU",
                cancellationToken).ConfigureAwait(false);

            if (cancellationToken.IsCancellationRequested || result.Canceled)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            if (result.ExitCode != 0 || !File.Exists(tempPath))
            {
                throw new InvalidOperationException(FrameShift.Core.Actions.MediaActionMessages.PreviewGenerationFailed());
            }

            return tempPath;
        }
        catch
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                }
            }

            throw;
        }
    }

    private static string BuildAnimatedPreviewGifFilter()
    {
        return $"fps={AnimatedPreviewFps},scale='if(gte(iw,ih),min(iw,{AnimatedPreviewMaxDimension}),-2)':'if(gte(iw,ih),-2,min(ih,{AnimatedPreviewMaxDimension}))':flags=lanczos";
    }
}
