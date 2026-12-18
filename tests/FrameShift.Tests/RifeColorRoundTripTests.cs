using FrameShift.Core.Actions;
using FrameShift.Core.AI.VideoInterpolation;
using Xunit;

namespace FrameShift.Tests;

public sealed class RifeColorRoundTripTests
{
    [Theory]
    [InlineData("bt709", "bt709", "iec61966-2-1", "tv")]
    [InlineData("bt709", "bt709", "bt709", "pc")]
    [InlineData("smpte170m", "smpte170m", "smpte170m", "tv")]
    public async Task RifeRgbIntermediates_PreserveSdrColor(string matrix, string primaries, string transfer, string range)
    {
        using var fixture = new VideoLoopExportFixture();
        var executable = fixture.Tools.ResolveFfmpegPath();
        await Run(["-v", "error", "-f", "lavfi", "-i", "testsrc2=s=160x96:r=10", "-t", "0.3",
            "-vf", $"scale=out_range={range},format=yuv420p,setparams=colorspace={matrix}:color_primaries={primaries}:color_trc={transfer}:range={range}",
            "-c:v", "libx264", "-crf", "0", "-pix_fmt", "yuv420p", "-color_range", range, fixture.Source]);
        var sourceProbe = await fixture.ReadProbeAsync(fixture.Source);
        Assert.Equal(range, sourceProbe.VideoColorRange);
        Assert.Equal(matrix, sourceProbe.VideoColorSpace);
        Assert.Equal(primaries, sourceProbe.VideoColorPrimaries);
        Assert.Equal(transfer, sourceProbe.VideoColorTransfer);
        var settings = new RifeInterpolateVideoSettings("rife-v426-x2", 2, 1);
        var rawPath = Path.Combine(fixture.Root, "images source.rgb");
        var decode = RifeRawVideoPipeline.BuildDecodeArguments(fixture.Source, sourceProbe).ToArray();
        decode[^1] = rawPath;
        await Run(decode);

        var rawOutput = Path.Combine(fixture.Root, "rife raw.mp4");
        var rawEncode = RifeRawVideoPipeline.BuildEncodeArguments(fixture.Source, rawOutput, "20", 160, 96,
            false, settings, 44100, "libx264", ["-crf", "0", "-pix_fmt", "yuv420p"], sourceProbe)
            .Select(argument => argument == "-" ? rawPath : argument).ToArray();
        await Run(rawEncode);

        var bmpOutput = Path.Combine(fixture.Root, "rife bmp.mp4");
        await Run(RifeInterpolateVideoAction.BuildExtractArguments(fixture.Source,
            Path.Combine(fixture.Root, "%08d.bmp"), sourceProbe));
        await Run(RifeInterpolateVideoAction.BuildEncodeArguments(fixture.Root, fixture.Source, bmpOutput, 20,
            new("CPU", "libx264", ["-crf", "0", "-pix_fmt", "yuv420p"]), false, settings, 44100, sourceProbe));

        foreach (var output in new[] { rawOutput, bmpOutput })
        {
            var actual = await fixture.ReadProbeAsync(output);
            Assert.Equal(matrix, actual.VideoColorSpace);
            Assert.Equal(primaries, actual.VideoColorPrimaries);
            Assert.Equal(transfer, actual.VideoColorTransfer);
            Assert.Equal(range, actual.VideoColorRange);

            // Compare the unchanged first RGB frame, allowing for chroma subsampling.
            var reference = (await File.ReadAllBytesAsync(rawPath)).Take(160 * 96 * 3);
            var decoded = output + ".rgb";
            await Run(["-v", "error", "-i", output, "-frames:v", "1", "-pix_fmt", "rgb24", "-f", "rawvideo", decoded]);
            var pixels = await File.ReadAllBytesAsync(decoded);
            Assert.InRange(reference.Zip(pixels, (before, after) => Math.Abs(before - after)).Average(), 0, 7);
        }

        async Task Run(IReadOnlyList<string> arguments)
        {
            var result = await fixture.Runner.RunCaptureAsync(executable, arguments, CancellationToken.None);
            Assert.True(result.Success, result.StandardError);
        }
    }
}
