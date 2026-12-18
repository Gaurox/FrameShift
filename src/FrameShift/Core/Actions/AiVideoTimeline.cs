using System.Globalization;
using FrameShift.Core.FFprobe;

namespace FrameShift.Core.Actions;

internal static class AiVideoTimeline
{
    private static string Number(double value) => value.ToString("0.#########", CultureInfo.InvariantCulture);

    internal static string[] Decode(MediaProbeResult? probe)
    {
        if (probe?.VideoFrameRate is not double rate) return [];
        var filter = $"fps={Number(rate)}";
        if (NeedsSdrConversion(probe))
        {
            var color = VideoLoopColorPolicy.Evaluate(probe);
            color.RequireSupported();
            filter = color.ConvertsToSdr ? color.Filter + "," + filter : filter;
        }
        return ["-vf", filter];
    }

    internal static string[] Offset(MediaProbeResult? probe, int divisor = 1)
    {
        if (probe is null) return [];
        var delay = (probe.VideoStartSeconds - probe.FormatStartSeconds) * divisor;
        return delay > 0 ? ["-itsoffset", Number(delay)] : [];
    }

    internal static IEnumerable<string> Output(MediaProbeResult? probe, int tail = 0)
    {
        if (probe is null) return [];
        var sar = probe.RequiresDisplayDimensionSwap ? 1 / probe.VideoSampleAspectRatio : probe.VideoSampleAspectRatio;
        var filter = ConversionActionHelper.EvenDimensionPad + $",setsar={Number(sar)}:max=10000";
        if (tail > 0) filter += $",tpad=stop={tail}:stop_mode=clone";
        // RGB intermediates (rawvideo and BMP) lose the original YUV matrix and tags.
        // Convert back using the same matrix and range before signalling them to the encoder.
        var convertedToSdr = NeedsSdrConversion(probe) && VideoLoopColorPolicy.Evaluate(probe).ConvertsToSdr;
        var matrix = convertedToSdr ? "bt709" : KnownColor(probe.VideoColorSpace);
        var primaries = convertedToSdr ? "bt709" : KnownColor(probe.VideoColorPrimaries);
        var transfer = convertedToSdr ? "bt709" : KnownColor(probe.VideoColorTransfer);
        var range = convertedToSdr ? "tv" : KnownColor(probe.VideoColorRange);

        // The output encoders produce YUV, so an RGB source needs a YUV matrix.
        if (matrix == "gbr") matrix = "bt709";
        var scaleMatrix = matrix is "bt709" or "fcc" or "bt470bg" or "smpte170m" or "smpte240m" or "bt2020nc"
            ? matrix : null;
        var scaleRange = range is "tv" or "pc" ? range : null;
        if (scaleMatrix is not null || scaleRange is not null)
            filter += $",scale=out_color_matrix={scaleMatrix ?? "auto"}:out_range={scaleRange ?? "auto"}";
        var colorTags = new List<string>();
        if (scaleMatrix is not null) colorTags.Add($"colorspace={scaleMatrix}");
        if (scaleRange is not null) colorTags.Add($"range={scaleRange}");
        if (primaries is not null) colorTags.Add($"color_primaries={primaries}");
        if (transfer is not null) colorTags.Add($"color_trc={transfer}");
        if (colorTags.Count > 0) filter += ",setparams=" + string.Join(":", colorTags);
        var args = new List<string> { "-vf", filter, "-fps_mode", "passthrough" };
        if (scaleMatrix is not null) args.AddRange(["-colorspace", scaleMatrix]);
        if (scaleRange is not null) args.AddRange(["-color_range", scaleRange]);
        if (primaries is not null) args.AddRange(["-color_primaries", primaries]);
        if (transfer is not null) args.AddRange(["-color_trc", transfer]);
        return args;
    }

    private static bool NeedsSdrConversion(MediaProbeResult probe) =>
        probe.VideoColorPrimaries == "bt2020" || probe.VideoColorTransfer is "smpte2084" or "arib-std-b67";

    private static string? KnownColor(string? value) =>
        string.IsNullOrWhiteSpace(value) || value is "unknown" or "unspecified" or "reserved" ? null : value;
}
