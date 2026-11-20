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

public sealed class CompressAudioAction : IFrameShiftAction
{
    private const int FallbackSampleRate = 44100;
    private const int FallbackChannels = 2;
    private const int MinTargetKbps = 48;

    private readonly FfmpegRunner _ffmpegRunner;
    private readonly FfprobeRunner _ffprobeRunner;
    private readonly ToolLocator _toolLocator;

    public CompressAudioAction(FfmpegRunner ffmpegRunner, FfprobeRunner ffprobeRunner, ToolLocator toolLocator)
    {
        _ffmpegRunner = ffmpegRunner;
        _ffprobeRunner = ffprobeRunner;
        _toolLocator = toolLocator;
    }

    public ActionDescriptor Descriptor { get; } = new(
        "compress-audio",
        L.Get("CompressAudioAction_Compress_Audio_7810ba2d"),
        L.Get("CompressAudioAction_Compresses_an_audio_file_using_a_pre_79b40691"));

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
        if (!AudioConversionCatalog.IsEditableExtension(sourceExtension))
        {
            return new ActionExecutionResult(false, MediaActionMessages.UnsupportedSourceFormat(sourceExtension, AudioConversionCatalog.EditableFormatsText));
        }

        if (!CompressAudioSettings.TryFromOptions(request.Options, out var settings, out var settingsError) || settings is null)
        {
            return new ActionExecutionResult(false, settingsError ?? MediaActionMessages.CompressAudioSettingsMissing());
        }

        if (settings.TargetBytes.HasValue && !CompressAudioSettings.IsTargetSizeSupportedForExtension(sourceExtension))
        {
            return new ActionExecutionResult(false, MediaActionMessages.CompressAudioTargetUnsupportedFormat(sourceExtension));
        }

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
        if (!probe.HasAudio)
        {
            request.ProgressReporter?.ReportState("failed", MediaActionMessages.MissingAudioTrack());
            return new ActionExecutionResult(false, MediaActionMessages.MissingAudioTrack());
        }

        if (probe.Duration is null || probe.Duration.Value.TotalSeconds <= 0)
        {
            request.ProgressReporter?.ReportState("failed", MediaActionMessages.DurationUnavailable());
            return new ActionExecutionResult(false, MediaActionMessages.DurationUnavailable());
        }

        var sampleRate = probe.PrimaryAudioSampleRate > 0 ? probe.PrimaryAudioSampleRate : FallbackSampleRate;
        var channels = probe.PrimaryAudioChannels > 0 ? probe.PrimaryAudioChannels : FallbackChannels;
        var durationSeconds = probe.Duration.Value.TotalSeconds;

        var outputExtension = sourceExtension == ".wave" ? ".wav" : sourceExtension;
        using var output = OutputOperation.ForFile(OutputPathHelper.GetOutputPath(request.InputPath, settings.OutputSuffix, outputExtension));
        var outputPath = output.WorkingPath;

        request.Logger.Log($"Running '{Descriptor.Id}' on '{Path.GetFileName(request.InputPath)}'...");
        request.ProgressReporter?.ReportState("processing", L.Get("CompressAudioAction_Preparing_audio_compression_on_CPU_8fa1b664"));

        try
        {
            if (settings.TargetBytes is long ceiling && new FileInfo(request.InputPath).Length <= ceiling)
            {
                await using (var source = File.OpenRead(request.InputPath))
                await using (var destination = File.Create(outputPath))
                    await source.CopyToAsync(destination, cancellationToken).ConfigureAwait(false);
                return ConversionActionHelper.CompleteOutput(output, request, Descriptor.DisplayName, cancellationToken);
            }

            // M4A supports multiple independent tracks. Keep the existing single-track
            // strategy for formats such as MP3 and WAV that cannot mux them.
            var audioTracks = probe.Streams.Where(s => s.CodecType == "audio" && s.Index >= 0).ToArray();
            var trackCount = sourceExtension == ".m4a" ? Math.Max(1, audioTracks.Length) : 1;
            var budget = settings.TargetBytes;
            for (var attempt = 0; ; attempt++)
            {
                var plans = new AudioEncodingPlan[trackCount];
                for (var index = 0; index < trackCount; index++)
                {
                    var track = index < audioTracks.Length ? audioTracks[index] : null;
                    var rate = track?.SampleRate is > 0 ? track.SampleRate : sampleRate;
                    var trackChannels = track?.Channels is > 0 ? track.Channels : channels;
                    plans[index] = budget.HasValue
                        ? BuildTargetSizePlan(sourceExtension, budget.Value / trackCount, durationSeconds, rate, trackChannels)
                        : BuildPresetPlan(sourceExtension, settings.ProfileId, rate, trackChannels);
                }
                var arguments = BuildArguments(request.InputPath, outputPath, plans);
                var result = await _ffmpegRunner.RunAsync(
                    ffmpegPath,
                    arguments,
                    probe.Duration,
                    request.ProgressReporter,
                    request.InputPath,
                    Descriptor.DisplayName,
                    "CPU",
                    cancellationToken).ConfigureAwait(false);

                if (result.Canceled)
                {
                    ConversionActionHelper.DeleteIfExists(outputPath);
                    request.ProgressReporter?.ReportState("canceled", L.Get("CompressAudioAction_Canceled_437433cc"));
                    return new ActionExecutionResult(false, MediaActionMessages.OperationCanceled(Descriptor.DisplayName), null, true, result.CancellationScope);
                }

                if (result.ExitCode != 0)
                {
                    ConversionActionHelper.DeleteIfExists(outputPath);
                    var failureMessage = ConversionActionHelper.GetFriendlyFfmpegError(result.StandardError, MediaActionMessages.FfmpegFailure("audio"));
                    request.ProgressReporter?.ReportState("failed", failureMessage);
                    return new ActionExecutionResult(false, failureMessage, null, false);
                }

                if (settings.TargetBytes is not long limit) break;
                var actual = new FileInfo(outputPath).Length;
                if (actual <= limit) break;
                if (attempt >= 3)
                    throw new InvalidOperationException(MediaActionMessages.CompressAudioTargetTooSmall());
                budget = (long)(budget!.Value * (limit / (double)actual) * 0.9);
            }
            return ConversionActionHelper.CompleteOutput(output, request, Descriptor.DisplayName, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            ConversionActionHelper.DeleteIfExists(outputPath);
            request.ProgressReporter?.ReportState("canceled", L.Get("CompressAudioAction_Canceled_437433cc"));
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

    private static AudioEncodingPlan BuildPresetPlan(string extension, string profileId, int sampleRate, int channels)
    {
        var maxRate = profileId switch
        {
            CompressAudioSettings.ProfileHigh => 48000,
            CompressAudioSettings.ProfileBalanced => 44100,
            _ => 32000
        };
        var targetRate = Math.Min(sampleRate, maxRate);
        if (targetRate < 16000)
        {
            targetRate = sampleRate;
        }

        var targetChannels = profileId == CompressAudioSettings.ProfileSmall && channels > 1 ? 1 : channels;
        if (targetChannels < 1)
        {
            targetChannels = 1;
        }

        if (extension is ".aac" or ".m4a")
            targetRate = new[] { 7350, 8000, 11025, 12000, 16000, 22050, 24000, 32000, 44100, 48000 }
                .MinBy(rate => Math.Abs(rate - targetRate));
        var rateArg = targetRate.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var chArg = targetChannels.ToString(System.Globalization.CultureInfo.InvariantCulture);

        return extension switch
        {
            ".mp3" => new AudioEncodingPlan("Audio", "libmp3lame", new[]
            {
                "-b:a", profileId == CompressAudioSettings.ProfileHigh ? "192k" : profileId == CompressAudioSettings.ProfileBalanced ? "128k" : "96k",
                "-ar", rateArg, "-ac", chArg
            }),
            ".wma" => new AudioEncodingPlan("Audio", "wmav2",
                ["-b:a", profileId == CompressAudioSettings.ProfileSmall ? "96k" : "160k",
                 "-ar", "44100", "-ac", targetChannels == 1 ? "1" : "2"]),
            ".aac" or ".m4a" => new AudioEncodingPlan("Audio", "aac", new[]
            {
                "-b:a", profileId == CompressAudioSettings.ProfileHigh ? "160k" : profileId == CompressAudioSettings.ProfileBalanced ? "128k" : "96k",
                "-ar", rateArg, "-ac", chArg
            }),
            ".ogg" => new AudioEncodingPlan("Audio", "libvorbis", new[]
            {
                "-q:a", profileId == CompressAudioSettings.ProfileHigh ? "5" : profileId == CompressAudioSettings.ProfileBalanced ? "4" : "3",
                "-ar", rateArg, "-ac", chArg
            }),
            ".flac" => new AudioEncodingPlan("Audio", "flac", new[]
            {
                "-compression_level", profileId == CompressAudioSettings.ProfileHigh ? "5" : "8",
                "-ar", rateArg, "-ac", chArg
            }),
            ".wav" or ".wave" => new AudioEncodingPlan("Audio",
                targetChannels > 2 ? "pcm_s24le" : profileId == CompressAudioSettings.ProfileHigh ? "adpcm_ms" : "adpcm_ima_wav",
                new[] { "-ar", rateArg, "-ac", chArg }),
            _ => throw new NotSupportedException(L.Format("CompressAudioAction_Unsupported_audio_format_0_for_compr_bdaaa2b6",extension))
        };
    }

    private static AudioEncodingPlan BuildTargetSizePlan(string extension, long targetBytes, double durationSeconds, int sampleRate, int channels)
    {
        var totalKbps = (int)Math.Floor(Math.Max(0, targetBytes - (extension == ".ogg" ? 4096 : 1024)) * 8.0 / durationSeconds / 1000.0 * 0.97);
        if (totalKbps < MinTargetKbps)
        {
            throw new InvalidOperationException(MediaActionMessages.CompressAudioTargetTooSmall());
        }

        var targetChannels = totalKbps < 80 && channels > 1 ? 1 : channels;
        if (targetChannels < 1)
        {
            targetChannels = 1;
        }

        var maxRate = totalKbps < 80 ? 32000 : 44100;
        var targetRate = Math.Min(sampleRate, maxRate);
        if (targetRate < 16000)
        {
            targetRate = sampleRate;
        }

        var codecMaxKbps = extension switch
        {
            ".mp3" => targetRate <= 24000 ? 160 : 320,
            ".ogg" => Math.Max(48, 240 * targetChannels * targetRate / 44100),
            _ => 512 * targetChannels
        };
        var bitrateArg = $"{Math.Min(totalKbps, codecMaxKbps)}k";
        if (extension is ".aac" or ".m4a")
            targetRate = new[] { 7350, 8000, 11025, 12000, 16000, 22050, 24000, 32000, 44100, 48000 }
                .MinBy(rate => Math.Abs(rate - targetRate));
        var rateArg = targetRate.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var chArg = targetChannels.ToString(System.Globalization.CultureInfo.InvariantCulture);

        return extension switch
        {
            ".mp3" => new AudioEncodingPlan("Audio", "libmp3lame",
                new[] { "-b:a", bitrateArg, "-ar", rateArg, "-ac", chArg }),
            ".m4a" => new AudioEncodingPlan("Audio", "aac",
                new[] { "-b:a", bitrateArg, "-ar", rateArg, "-ac", chArg }),
            ".ogg" => new AudioEncodingPlan("Audio", "libvorbis",
                new[] { "-b:a", bitrateArg, "-ar", rateArg, "-ac", chArg }),
            _ => throw new InvalidOperationException(MediaActionMessages.CompressAudioTargetUnsupportedFormat(extension))
        };
    }

    private static IReadOnlyList<string> BuildArguments(string inputPath, string outputPath, IReadOnlyList<AudioEncodingPlan> plans)
    {
        var args = new List<string>
        {
            "-hide_banner",
            "-loglevel", "error",
            "-stats_period", "0.25",
            "-progress", "pipe:1",
            "-nostats",
            "-y",
            "-i", inputPath,
            "-vn",
            "-sn",
            "-dn"
        };

        for (var index = 0; index < plans.Count; index++)
        {
            var plan = plans[index];
            var specifier = FormattableString.Invariant($":a:{index}");
            args.AddRange(["-map", $"0{specifier}", $"-c{specifier}", plan.Codec]);
            for (var option = 0; option < plan.Args.Count; option += 2)
            {
                var name = plan.Args[option];
                args.Add(FormattableString.Invariant($"{name}{(name.EndsWith(":a", StringComparison.Ordinal) ? $":{index}" : specifier)}"));
                args.Add(plan.Args[option + 1]);
            }
        }
        args.Add(outputPath);
        return args;
    }

    private static string NormalizeExtension(string extension) =>
        string.IsNullOrWhiteSpace(extension)
            ? string.Empty
            : extension.Trim().ToLowerInvariant();
}
