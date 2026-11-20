using System.Text;
using FrameShift.Core.Actions;
using FrameShift.Core.Logging;
using Xunit;

namespace FrameShift.Tests;

public sealed class EncodingAuditRegressionTests
{
    [Fact]
    public async Task FrameCutUsesDecodedOrdinalsAndRejectsARangePastEof()
    {
        using var fixture = new VideoLoopExportFixture();
        await fixture.RunAsync(["-f", "lavfi", "-i", "testsrc2=s=96x64:r=2:d=10",
            "-vf", "settb=1/1000,setpts='if(lt(N,10),N*60,600+(N-10)*300)'",
            "-fps_mode", "passthrough", "-enc_time_base", "1/1000", "-c:v", "libx264", "-bf", "0", fixture.Source]);

        var ffprobe = fixture.Tools.ResolveFfprobePath();
        var probe = await fixture.ReadProbeAsync(fixture.Source);
        Assert.False(probe.HasExactVideoFrameCount);
        Assert.Equal(20, await fixture.Prober.CountVideoFramesAsync(ffprobe, fixture.Source, CancellationToken.None));

        var cut = await ApplyAsync("cut-video", fixture.Source, new CutVideoSettings(15, 18, 2).ToOptions());
        Assert.True(cut.Success, cut.Message);
        Assert.EndsWith("__frame_15_to_18.mkv", cut.OutputPath);
        Assert.Equal(4, await fixture.Prober.CountVideoFramesAsync(ffprobe, cut.OutputPath!, CancellationToken.None));

        var beyondEof = await ApplyAsync("cut-video", fixture.Source, new CutVideoSettings(19, 21, 2).ToOptions());
        Assert.False(beyondEof.Success);
        Assert.Null(beyondEof.OutputPath);
        Assert.Empty(Directory.GetDirectories(fixture.Root, ".frameshift-*"));
    }

    [Fact]
    public async Task Mp4CutAndRetimingPreserveTheFinalDisplayInterval()
    {
        using var fixture = new VideoLoopExportFixture();
        var regular = Path.Combine(fixture.Root, "quatre images.mp4");
        var held = Path.Combine(fixture.Root, "pose finale.mp4");
        await fixture.RunAsync(["-f", "lavfi", "-i", "testsrc2=s=96x64:r=4:d=1",
            "-c:v", "libx264", "-bf", "0", "-video_track_timescale", "4000", regular]);
        await fixture.RunAsync(["-i", regular, "-c", "copy", "-bsf:v", "setts=duration='if(eq(N,3),8000,DURATION)'",
            "-video_track_timescale", "4000", held]);

        var cut = await ApplyAsync("cut-video", held, new CutVideoSettings(1, 4, 4).ToOptions());
        var faster = await ApplyAsync("change-video-speed", held, new ChangeSpeedSettings(2, true).ToOptions());

        Assert.True(cut.Success, cut.Message);
        Assert.True(faster.Success, faster.Message);
        foreach (var (output, seconds) in new[] { (cut.OutputPath!, 2.75), (faster.OutputPath!, 1.375) })
        {
            var probe = await fixture.ReadProbeAsync(output);
            Assert.Equal(4, probe.EstimatedVideoFrameCount);
            Assert.Equal(seconds, probe.VideoDurationSeconds!.Value, 5);
        }
    }

    [Fact]
    public async Task Windows1252SubtitlesAndQuickTimeTimecodeSurviveExport()
    {
        using var fixture = new VideoLoopExportFixture();
        var movie = Path.Combine(fixture.Root, "caméra.mov");
        var captions = Path.Combine(fixture.Root, "texte ancien.srt");
        const string line = "Déjà l’été – 15 €";
        var encoding = CodePagesEncodingProvider.Instance.GetEncoding(1252)!;
        await File.WriteAllTextAsync(captions,
            $"1\n00:00:00,100 --> 00:00:00,900 X1:40 X2:240 Y1:25 Y2:70\n{line}\n", encoding);
        await fixture.RunAsync(["-f", "lavfi", "-i", "color=s=320x180:d=1", "-c:v", "libx264", "-timecode", "01:00:00:00", movie]);

        var selectable = await ApplyAsync("add-subtitles-video", movie, new AddSubtitlesToVideoSettings(captions).ToOptions());
        Assert.True(selectable.Success, selectable.Message);
        Assert.EndsWith(".mov", selectable.OutputPath);
        var probe = await fixture.ReadProbeAsync(selectable.OutputPath!);
        Assert.Contains(probe.Streams, s => s.CodecType == "data" && s.CodecTag == "tmcd");
        var extracted = Path.Combine(fixture.Root, "texte exporté.srt");
        await fixture.RunAsync(["-i", selectable.OutputPath!, "-map", "0:s:0", extracted]);
        Assert.Contains(line, await File.ReadAllTextAsync(extracted));

        var ass = await AddSubtitlesToVideoSubtitleSourceLoader.PrepareAssInputAsync(captions, probe,
            AddSubtitlesToVideoBurnSettings.Default, CancellationToken.None);
        try
        {
            Assert.Contains(line, await File.ReadAllTextAsync(ass.AssFilePath));
        }
        finally
        {
            File.Delete(ass.AssFilePath);
        }
    }

    [Fact]
    public async Task CompressingBilingualM4aKeepsTheDefaultTrackWithinTheBudget()
    {
        using var fixture = new VideoLoopExportFixture();
        var input = Path.Combine(fixture.Root, "deux langues.m4a");
        await fixture.RunAsync(["-f", "lavfi", "-i", "sine=frequency=440:sample_rate=48000:d=3",
            "-f", "lavfi", "-i", "sine=frequency=880:sample_rate=44100:d=3",
            "-map", "0:a", "-map", "1:a", "-c:a", "alac", "-disposition:a:0", "0", "-disposition:a:1", "default", input]);

        var budget = new FileInfo(input).Length - 1;
        var result = await ApplyAsync("compress-audio", input, new CompressAudioSettings("balanced", budget).ToOptions());
        Assert.True(result.Success, result.Message);
        Assert.True(new FileInfo(result.OutputPath!).Length <= budget);
        var audio = (await fixture.ReadProbeAsync(result.OutputPath!)).Streams.Where(s => s.CodecType == "audio").ToArray();
        Assert.Equal(2, audio.Length);
        Assert.All(audio, s => Assert.Equal("aac", s.CodecName));
        Assert.False(audio[0].IsDefault);
        Assert.True(audio[1].IsDefault);
    }

    private static Task<ActionExecutionResult> ApplyAsync(string id, string path, IReadOnlyDictionary<string, string> options)
    {
        Assert.True(ActionRegistry.CreateDefault().TryGet(id, out var action));
        return action!.ExecuteAsync(new ActionRequest(path, new AppLogger(), null, options), CancellationToken.None);
    }
}
