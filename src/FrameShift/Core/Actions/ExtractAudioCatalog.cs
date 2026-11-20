using System;
using System.Collections.Generic;
using FrameShift.Core.FFprobe;

namespace FrameShift.Core.Actions;

public sealed record ExtractAudioTarget(string Id, string DisplayName, string Description) : IConversionChoice;

public sealed record ExtractAudioPlan(
    string TargetId,
    string OutputExtension,
    string Codec,
    IReadOnlyList<string> Args,
    bool CopyAudio,
    string StrategyDescription);

public static class ExtractAudioCatalog
{
    private static readonly ExtractAudioTarget[] Targets =
    [
        new("mp3", "MP3", L.Get("ExtractAudioCatalog_Extract_the_first_audio_track_to_MP3_232aff8d")),
        new("wav", "WAV", L.Get("ExtractAudioCatalog_Extract_the_first_audio_track_to_WAV_17c30a46")),
        new("flac", "FLAC", L.Get("ExtractAudioCatalog_Extract_the_first_audio_track_to_FLA_c46bc4b1")),
        new("m4a", "M4A", L.Get("ExtractAudioCatalog_Extract_the_first_audio_track_to_M4A_96704f35")),
        new("ogg", "OGG", L.Get("ExtractAudioCatalog_Extract_the_first_audio_track_to_OGG_fc43f142"))
    ];

    public static IReadOnlyList<IConversionChoice> GetTargets() => Targets;

    public static bool IsSupportedTarget(string id)
    {
        foreach (var target in Targets)
        {
            if (string.Equals(target.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static ExtractAudioTarget GetTargetById(string id)
    {
        foreach (var target in Targets)
        {
            if (string.Equals(target.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                return target;
            }
        }

        return Targets[0];
    }

    public static ExtractAudioPlan CreatePlan(string targetId, MediaProbeResult probe)
    {
        var normalizedTarget = targetId.Trim().ToLowerInvariant();
        var sourceCodec = probe.AudioCodecs.Count > 0
            ? NormalizeCodec(probe.AudioCodecs[0])
            : string.Empty;

        return normalizedTarget switch
        {
            "mp3" => sourceCodec == "mp3"
                ? new ExtractAudioPlan("mp3", ".mp3", "copy", [], true, "copy mp3 stream")
                : new ExtractAudioPlan("mp3", ".mp3", "libmp3lame", ["-b:a", "320k"], false, "encode mp3 320k"),
            "wav" when sourceCodec.EndsWith("be", StringComparison.Ordinal) && IsWaveCopyCodec(sourceCodec[..^2] + "le") =>
                new ExtractAudioPlan("wav", ".wav", sourceCodec[..^2] + "le", [], false, "convert PCM byte order"),
            "wav" => IsWaveCopyCodec(sourceCodec)
                ? new ExtractAudioPlan("wav", ".wav", "copy", [], true, $"copy {sourceCodec} stream")
                : CreateWaveEncodePlan(sourceCodec, probe.Streams.FirstOrDefault(s => s.CodecType == "audio")?.BitDepth),
            "flac" => sourceCodec == "flac"
                ? new ExtractAudioPlan("flac", ".flac", "copy", [], true, "copy flac stream")
                : new ExtractAudioPlan("flac", ".flac", "flac", ["-compression_level", "5"], false, "encode flac level 5"),
            "m4a" => sourceCodec is "aac" or "alac"
                ? new ExtractAudioPlan("m4a", ".m4a", "copy", [], true, $"copy {sourceCodec} stream")
                : new ExtractAudioPlan("m4a", ".m4a", "aac", ["-b:a", "256k"], false, "encode aac 256k"),
            "ogg" => sourceCodec is "vorbis" or "opus"
                ? new ExtractAudioPlan("ogg", ".ogg", "copy", [], true, $"copy {sourceCodec} stream")
                : new ExtractAudioPlan("ogg", ".ogg", "libvorbis", ["-q:a", "6"], false, "encode vorbis q6"),
            _ => throw new NotSupportedException(L.Format("ExtractAudioCatalog_Unsupported_extraction_target_0_c3917520",targetId))
        };
    }

    private static ExtractAudioPlan CreateWaveEncodePlan(string sourceCodec, int? bitDepth)
    {
        var codec = sourceCodec is "flac" or "alac" ? bitDepth switch
        {
            > 24 => "pcm_s32le",
            > 16 => "pcm_s24le",
            _ => "pcm_s16le"
        } : "pcm_s16le";

        return new ExtractAudioPlan("wav", ".wav", codec, [], false, $"encode {codec}");
    }

    internal static string GetWaveCodec(string? codec) => codec is not null && IsWaveCopyCodec(codec) ? codec : "pcm_s16le";

    private static bool IsWaveCopyCodec(string codec)
    {
        return codec is "pcm_s16le" or "pcm_s24le" or "pcm_s32le" or "pcm_f32le" or "pcm_f64le" or "pcm_u8" or "pcm_alaw" or "pcm_mulaw";
    }

    private static string NormalizeCodec(string codec)
    {
        return string.IsNullOrWhiteSpace(codec)
            ? string.Empty
            : codec.Trim().ToLowerInvariant();
    }
}
