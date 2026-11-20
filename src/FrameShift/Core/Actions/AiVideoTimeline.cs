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
        if (probe.VideoColorPrimaries == "bt2020" || probe.VideoColorTransfer is "smpte2084" or "arib-std-b67")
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
        var bt709 = probe.VideoColorPrimaries == "bt2020" || probe.VideoColorTransfer is "smpte2084" or "arib-std-b67" ||
            probe.VideoColorTransfer == "bt709" && probe.VideoColorPrimaries is null or "bt709";
        if (bt709) filter += ",scale=out_color_matrix=bt709:out_range=tv,setparams=range=limited:color_primaries=bt709:color_trc=bt709:colorspace=bt709";
        var args = new List<string> { "-vf", filter, "-fps_mode", "passthrough" };
        if (bt709)
            args.AddRange(["-colorspace", "bt709", "-color_trc", "bt709", "-color_primaries", "bt709"]);
        return args;
    }
}
