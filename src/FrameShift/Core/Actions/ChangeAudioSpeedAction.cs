using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using FrameShift.Core.FFmpeg;
using FrameShift.Core.FFprobe;
using FrameShift.Core.Helpers;

namespace FrameShift.Core.Actions;

public sealed class ChangeAudioSpeedAction : IFrameShiftAction
{
    private const int FallbackSampleRate = 44100;

    private readonly FfmpegRunner _ffmpegRunner;
    private readonly FfprobeRunner _ffprobeRunner;
    private readonly ToolLocator _toolLocator;

    public ChangeAudioSpeedAction(FfmpegRunner ffmpegRunner, FfprobeRunner ffprobeRunner, ToolLocator toolLocator)
    {
        _ffmpegRunner = ffmpegRunner;
        _ffprobeRunner = ffprobeRunner;
        _toolLocator = toolLocator;
    }

    public ActionDescriptor Descriptor { get; } = new(
        "change-audio-speed",
        L.Get("ChangeAudioSpeedAction_Change_Audio_Speed_fbfa40e5"),
        L.Get("ChangeAudioSpeedAction_Changes_the_playback_speed_of_an_aud_771a2450"));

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
            return new ActionExecutionResult(false, MediaActionMessages.UnsupportedSourceFormat(
                sourceExtension, AudioConversionCatalog.EditableFormatsText));
        }

        if (!ChangeSpeedSettings.TryFromOptions(request.Options, out var settings, out var settingsError) || settings is null)
        {
            return new ActionExecutionResult(false, settingsError ?? MediaActionMessages.ChangeSpeedSettingsMissing());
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

        var track = probe.DefaultAudioStream;
        if (track is null) return new(false, MediaActionMessages.MissingAudioTrack());
        var sourceDurationSeconds = track.DurationSeconds
            ?? probe.Duration.Value.TotalSeconds;
        var sampleRate = track.SampleRate > 0 ? track.SampleRate : FallbackSampleRate;
        var targetDurationSeconds = settings.EstimatedOutputDuration(sourceDurationSeconds);
        var outputExtension = sourceExtension == ".wave" ? ".wav" : sourceExtension;
        using var output = OutputOperation.ForFile(OutputPathHelper.GetOutputPath(request.InputPath, settings.OutputSuffix, outputExtension));
        var outputPath = output.WorkingPath;

        request.Logger.Log($"Running '{Descriptor.Id}' on '{Path.GetFileName(request.InputPath)}'...");
        request.Logger.Log($"SpeedFactor: {settings.SpeedFactor:0.######}, keepPitch={settings.KeepPitch}, sampleRate={sampleRate}");
        request.ProgressReporter?.ReportState("processing", L.Get("ChangeAudioSpeedAction_Changing_audio_speed_080f2763"));

        try
        {
            var arguments = BuildArguments(request.InputPath, outputPath, outputExtension, settings, sampleRate, track.CodecName, track.Index, targetDurationSeconds);
            var result = await _ffmpegRunner.RunAsync(
                ffmpegPath,
                arguments,
                TimeSpan.FromSeconds(targetDurationSeconds),
                request.ProgressReporter,
                request.InputPath,
                Descriptor.DisplayName,
                "Audio",
                cancellationToken).ConfigureAwait(false);

            if (result.Canceled)
            {
                ConversionActionHelper.DeleteIfExists(outputPath);
                request.ProgressReporter?.ReportState("canceled", L.Get("ChangeAudioSpeedAction_Canceled_437433cc"));
                return new ActionExecutionResult(false, MediaActionMessages.OperationCanceled(Descriptor.DisplayName), null, true, result.CancellationScope);
            }

            if (result.ExitCode != 0 || !File.Exists(outputPath))
            {
                ConversionActionHelper.DeleteIfExists(outputPath);
                var failureMessage = ConversionActionHelper.GetFriendlyFfmpegError(result.StandardError, L.Get("ChangeAudioSpeedAction_FFmpeg_failed_during_audio_speed_cha_fd6cb22d"));
                request.ProgressReporter?.ReportState("failed", failureMessage);
                return new ActionExecutionResult(false, failureMessage, null, false);
            }

            return ConversionActionHelper.CompleteOutput(output, request, Descriptor.DisplayName, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            ConversionActionHelper.DeleteIfExists(outputPath);
            request.ProgressReporter?.ReportState("canceled", L.Get("ChangeAudioSpeedAction_Canceled_437433cc"));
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
        string extension,
        ChangeSpeedSettings settings,
        int sampleRate, string? sourceCodec, int streamIndex, double outputDuration)
    {
        var args = new List<string>
        {
            "-hide_banner",
            "-loglevel", "error",
            "-stats_period", "0.25",
            "-progress", "pipe:1",
            "-nostats",
            "-y",
            "-i", inputPath, "-map", $"0:{streamIndex}",
            "-vn"
        };

        string audioFilter;
        if (settings.KeepPitch)
        {
            audioFilter = "apad=pad_dur=2," + BuildAtempoChain(settings.SpeedFactor) +
                ",atrim=duration=" + outputDuration.ToString("0.#########", System.Globalization.CultureInfo.InvariantCulture);
        }
        else
        {
            var targetRate = Math.Max(1000, (int)Math.Round(sampleRate * settings.SpeedFactor));
            audioFilter = $"asetrate={targetRate},aresample={sampleRate}";
        }

        args.Add("-filter:a");
        args.Add(audioFilter);

        var encodingPlan = GetEncodingPlan(extension, sourceCodec);
        args.Add("-c:a");
        args.Add(encodingPlan.Codec);
        args.AddRange(encodingPlan.Args);

        args.Add(outputPath);
        return args;
    }

    // atempo only accepts [0.5, 2.0], so chain multiple stages for extreme factors.
    internal static string BuildAtempoChain(double factor)
    {
        var parts = new List<string>();
        var remaining = factor;

        while (remaining > 2.0)
        {
            parts.Add("atempo=2.0");
            remaining /= 2.0;
        }

        while (remaining < 0.5)
        {
            parts.Add("atempo=0.5");
            remaining /= 0.5;
        }

        parts.Add($"atempo={remaining.ToString("0.######", CultureInfo.InvariantCulture)}");
        return string.Join(",", parts);
    }

    private static AudioEncodingPlan GetEncodingPlan(string extension, string? sourceCodec)
    {
        return extension switch
        {
            ".mp3"  => new AudioEncodingPlan("Audio", "libmp3lame", ["-b:a", "320k"]),
            ".wav"  => new AudioEncodingPlan("Audio", ExtractAudioCatalog.GetWaveCodec(sourceCodec), []),
            ".flac" => new AudioEncodingPlan("Audio", "flac", ["-compression_level", "5"]),
            ".wma" => new AudioEncodingPlan("Audio", "wmav2", ["-b:a", "192k", "-ar", "44100", "-ac", "2"]),
            ".aac" or ".m4a" => new AudioEncodingPlan("Audio", "aac", ["-b:a", "256k"]),
            ".ogg"  => new AudioEncodingPlan("Audio", "libvorbis", ["-q:a", "6"]),
            _       => throw new NotSupportedException(L.Format("ChangeAudioSpeedAction_Unsupported_audio_extension_0_433af169",extension))
        };
    }

    private static string NormalizeExtension(string extension)
    {
        return string.IsNullOrWhiteSpace(extension)
            ? string.Empty
            : extension.Trim().ToLowerInvariant();
    }
}
