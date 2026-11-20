namespace FrameShift.Core.FFprobe;

public sealed record MediaStreamInfo(
    int Index,
    string CodecType,
    string? CodecName)
{
    internal double? StartSeconds { get; init; }
    internal bool IsDefault { get; init; }
    internal double? DurationSeconds { get; init; }
    internal int SampleRate { get; init; }
    internal int Channels { get; init; }
    internal int? BitDepth { get; init; }
    internal string? CodecTag { get; init; }
    internal bool IsAttachedPicture { get; init; }
}
