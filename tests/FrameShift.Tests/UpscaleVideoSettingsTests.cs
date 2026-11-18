using System.Collections.Generic;
using FrameShift.Core.AI.Upscale;
using FrameShift.Core.Actions;
using Xunit;

namespace FrameShift.Tests;

public sealed class UpscaleVideoSettingsTests
{
    [Theory]
    [InlineData("2", 2)]
    [InlineData("3", 3)]
    [InlineData("4", 4)]
    public void TryFromOptions_AcceptsSupportedScale(string value, int expected)
    {
        var options = new Dictionary<string, string>
        {
            [ActionOptionKeys.UpscaleModel] = "realesr-general-x4v3",
            [ActionOptionKeys.UpscaleScale] = value
        };

        var success = UpscaleVideoSettings.TryFromOptions(options, out var settings, out var error);

        Assert.True(success);
        Assert.Null(error);
        Assert.NotNull(settings);
        Assert.Equal(expected, settings!.ScaleFactor);
        Assert.Equal($"_upscaled_{expected}x", settings.OutputSuffix);
    }

    [Fact]
    public void TryFromOptions_UsesVideoDefaultsWhenOptionsAreAbsent()
    {
        var success = UpscaleVideoSettings.TryFromOptions(null, out var settings, out var error);

        Assert.True(success);
        Assert.Null(error);
        Assert.Equal("realesr-general-x4v3", settings!.ModelId);
        Assert.Equal(4, settings.ScaleFactor);
        Assert.False(settings.PreferCuda);
    }

    [Theory]
    [InlineData("realesr-general-x4v3", "4", true)]
    [InlineData("realesr-animevideov3", "2", true)]
    [InlineData("realesr-general-x4v3", "2", false)]
    [InlineData("realesr-animevideov3", "3", false)]
    [InlineData("realesrgan-x4plus-video", "4", false)]
    public void ExperimentalCudaIsLimitedToQualifiedPresets(string model, string scale, bool expected)
    {
        var options = new Dictionary<string, string>
        {
            [ActionOptionKeys.UpscaleModel] = model,
            [ActionOptionKeys.UpscaleScale] = scale,
            [ActionOptionKeys.UpscaleDevice] = "CUDA"
        };

        Assert.Equal(expected, UpscaleVideoSettings.TryFromOptions(options, out var settings, out var error));
        if (expected)
        {
            Assert.True(settings!.PreferCuda);
            Assert.Equal("cuda", settings.ToOptions()[ActionOptionKeys.UpscaleDevice]);
        }
        else Assert.NotNull(error);
    }

    [Fact]
    public void ExperimentalCudaRejectsCustomTargets()
    {
        var options = new Dictionary<string, string>
        {
            [ActionOptionKeys.UpscaleDevice] = "cuda",
            [ActionOptionKeys.UpscaleTargetWidth] = "2560",
            [ActionOptionKeys.UpscaleTargetHeight] = "1440"
        };

        Assert.False(UpscaleVideoSettings.TryFromOptions(options, out _, out _));
    }

    [Theory]
    [InlineData("1")]
    [InlineData("5")]
    [InlineData("invalid")]
    public void TryFromOptions_RejectsUnsupportedScale(string value)
    {
        var options = new Dictionary<string, string>
        {
            [ActionOptionKeys.UpscaleScale] = value
        };

        var success = UpscaleVideoSettings.TryFromOptions(options, out var settings, out var error);

        Assert.False(success);
        Assert.Null(settings);
        Assert.NotNull(error);
    }

    [Fact]
    public void TryFromOptions_AcceptsPairedCustomTarget()
    {
        var options = new Dictionary<string, string>
        {
            [ActionOptionKeys.UpscaleModel] = "realesr-animevideov3",
            [ActionOptionKeys.UpscaleTargetWidth] = "3840",
            [ActionOptionKeys.UpscaleTargetHeight] = "2160"
        };

        var success = UpscaleVideoSettings.TryFromOptions(options, out var settings, out var error);

        Assert.True(success);
        Assert.Null(error);
        Assert.Equal(3840, settings!.TargetWidth);
        Assert.Equal(2160, settings.TargetHeight);
        Assert.Equal("_upscaled_3840x2160", settings.OutputSuffix);
    }

    [Fact]
    public void TryFromOptions_RejectsUnpairedCustomTarget()
    {
        var options = new Dictionary<string, string>
        {
            [ActionOptionKeys.UpscaleTargetWidth] = "3840"
        };

        var success = UpscaleVideoSettings.TryFromOptions(options, out var settings, out var error);

        Assert.False(success);
        Assert.Null(settings);
        Assert.NotNull(error);
    }

    [Fact]
    public void Catalog_PreservesImagePickerModels_AndPinsVideoChecksums()
    {
        Assert.Equal(3, UpscaleModelCatalog.GetImageModels().Count);
        Assert.Equal("realesrgan-x4plus", UpscaleModelCatalog.GetDefault().Id);
        Assert.Equal("realesr-general-x4v3", UpscaleModelCatalog.GetDefaultVideo().Id);
        Assert.Equal(3, UpscaleModelCatalog.GetVideoModels().Count);

        foreach (var model in UpscaleModelCatalog.GetImageModels())
        {
            Assert.Equal("upscale-image-onnx", model.Folder);
            Assert.Contains("/upscale-image-onnx/", model.DownloadUrl);
            Assert.Equal("upscale-onnx", model.LegacyFolder);
        }

        foreach (var model in UpscaleModelCatalog.GetVideoModels())
        {
            Assert.Equal("upscale-video-onnx", model.Folder);
            Assert.Contains("/upscale-video-onnx/", model.DownloadUrl);
            Assert.Equal("upscale-onnx", model.LegacyFolder);
            Assert.False(UpscaleModelCatalog.IsSha256Placeholder(model.ExpectedSha256));
            Assert.Matches("^[0-9A-F]{64}$", model.ExpectedSha256);
            Assert.True(model.ExpectedSizeBytes > 0);
        }

        Assert.Contains(
            UpscaleModelCatalog.GetVideoModels(),
            model => model.Id == "realesrgan-x4plus-video");
        Assert.DoesNotContain(
            UpscaleModelCatalog.GetVideoModels(),
            model => model.Id == "realesrgan-x4plus");

        Assert.NotNull(UpscaleModelCatalog.GetById("realesr-animevideov3-x2"));
        Assert.NotNull(UpscaleModelCatalog.GetById("realesr-animevideov3-x3"));
    }

    [Theory]
    [InlineData(2, "realesr-animevideov3-x2")]
    [InlineData(3, "realesr-animevideov3-x3")]
    [InlineData(4, "realesr-animevideov3")]
    public void ResolveVideoExecutionModel_SelectsAnimeVariantForPresetScale(int requestedScale, string expectedModelId)
    {
        var selected = UpscaleModelCatalog.GetById("realesr-animevideov3");
        Assert.NotNull(selected);

        var resolved = UpscaleModelCatalog.ResolveVideoExecutionModel(
            selected!,
            new UpscaleRequest(Factor: requestedScale),
            1280,
            720);

        Assert.Equal(expectedModelId, resolved.Id);
    }

    [Theory]
    [InlineData(1920, 1080, "realesr-animevideov3-x2")]
    [InlineData(3200, 1800, "realesr-animevideov3-x3")]
    [InlineData(3840, 2160, "realesr-animevideov3-x3")]
    public void ResolveVideoExecutionModel_SelectsAnimeVariantForCustomTarget(int targetWidth, int targetHeight, string expectedModelId)
    {
        var selected = UpscaleModelCatalog.GetById("realesr-animevideov3");
        Assert.NotNull(selected);

        var resolved = UpscaleModelCatalog.ResolveVideoExecutionModel(
            selected!,
            new UpscaleRequest(TargetWidth: targetWidth, TargetHeight: targetHeight),
            1280,
            720);

        Assert.Equal(expectedModelId, resolved.Id);
    }
}
