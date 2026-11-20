using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FrameShift.Core.Actions;
using FrameShift.Core.Logging;
using FrameShift.Core.Helpers;

namespace FrameShift.Core.FFprobe;

public sealed class FfprobeRunner
{
    private readonly AppLogger _logger;

    private readonly TimeSpan _probeTimeout;
    private readonly int _captureLimit;
    public FfprobeRunner(AppLogger logger) : this(logger, TimeSpan.FromSeconds(30)) { }
    internal FfprobeRunner(AppLogger logger, TimeSpan probeTimeout, int captureLimit = BoundedProcessText.CaptureLimit)
    {
        _logger = logger;
        _probeTimeout = probeTimeout;
        _captureLimit = captureLimit;
    }

    public ProcessStartInfo CreateStartInfo(string executablePath, IReadOnlyCollection<string> arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        return startInfo;
    }

    public async Task<MediaProbeAttemptResult> TryProbeMediaAsync(
        string executablePath,
        string inputPath,
        CancellationToken cancellationToken,
        bool includeChapters = false)
    {
        const string entries = "format=duration,start_time:stream=index,codec_type,codec_name,codec_tag_string,field_order,width,height,sample_aspect_ratio,avg_frame_rate,r_frame_rate,nb_frames,duration,start_time,sample_rate,channels,pix_fmt,color_space,color_transfer,color_primaries,color_range,profile,bits_per_raw_sample,bit_rate:stream_disposition=attached_pic,default:stream_tags=rotate,DURATION:stream_side_data=rotation,side_data_type,max_luminance,max_content";
        var arguments = new[]
        {
            "-v", "error",
            "-show_entries", includeChapters ? entries + ":chapter=start_time,end_time:chapter_tags" : entries,
            "-of", "json",
            inputPath
        };

        var result = await RunProbeAsync(executablePath, arguments, cancellationToken).ConfigureAwait(false);
        if (!result.Success || string.IsNullOrWhiteSpace(result.Output))
        {
            return new MediaProbeAttemptResult(null, ConversionActionHelper.GetFriendlyProbeError(result.StandardError));
        }

        try
        {
            using var document = JsonDocument.Parse(result.Output);
            if (!document.RootElement.TryGetProperty("streams", out var streamsElement))
            {
                return new MediaProbeAttemptResult(null, ConversionActionHelper.GetFriendlyProbeError(result.StandardError));
            }

            var streams = new List<MediaStreamInfo>();
            var audioCodecs = new List<string>();
            var subtitleCodecs = new List<string>();
            var hasVideo = false;
            var videoCodec = default(string);
            var videoWidth = 0;
            var videoHeight = 0;
            double? videoFrameRate = null;
            long? videoFrameCount = null;
            double? videoStreamDurationSeconds = null;
            var primaryAudioSampleRate = 0;
            var primaryAudioChannels = 0;
            var rotationDegrees = 0;
            var videoPixelFormat = default(string);
            var videoFieldOrder = default(string);
            var videoColorSpace = default(string);
            var videoColorTransfer = default(string);
            var videoColorPrimaries = default(string);
            var videoColorRange = default(string);
            double? videoPeakLuminanceNits = null;
            var videoProfile = default(string);
            int? videoBitDepth = null;
            long? videoBitRate = null;
            var videoStartSeconds = 0d;
            var videoSampleAspectRatio = 1d;

            foreach (var streamElement in streamsElement.EnumerateArray())
            {
                var index = streamElement.TryGetProperty("index", out var indexElement)
                    ? indexElement.GetInt32()
                    : -1;
                var codecType = streamElement.TryGetProperty("codec_type", out var typeElement)
                    ? typeElement.GetString() ?? string.Empty
                    : string.Empty;
                var codecName = streamElement.TryGetProperty("codec_name", out var codecElement)
                    ? codecElement.GetString()
                    : null;

                var hasStart = double.TryParse(GetStringValue(streamElement, "start_time"), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out var start) && double.IsFinite(start);
                var stream = new MediaStreamInfo(index, codecType, codecName)
                {
                    StartSeconds = hasStart ? start : null,
                    IsDefault = streamElement.TryGetProperty("disposition", out var disposition) && GetPositiveInt(disposition, "default") != 0,
                    DurationSeconds = ReadStreamDuration(streamElement, start),
                    SampleRate = GetPositiveInt(streamElement, "sample_rate"),
                    Channels = GetPositiveInt(streamElement, "channels"),
                    BitDepth = TryParseBitDepth(GetStringValue(streamElement, "bits_per_raw_sample")),
                    CodecTag = GetStringValue(streamElement, "codec_tag_string"),
                    IsAttachedPicture = IsAttachedPicture(streamElement)
                };
                streams.Add(stream);

                if (string.Equals(codecType, "audio", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(codecName))
                {
                    audioCodecs.Add(codecName.ToLowerInvariant());
                    if (primaryAudioSampleRate == 0)
                        primaryAudioSampleRate = stream.SampleRate;

                    if (primaryAudioChannels == 0 &&
                        streamElement.TryGetProperty("channels", out var chElement) &&
                        chElement.TryGetInt32(out var parsedChannels) &&
                        parsedChannels > 0)
                    {
                        primaryAudioChannels = parsedChannels;
                    }
                }
                else if (string.Equals(codecType, "subtitle", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(codecName))
                {
                    subtitleCodecs.Add(codecName.ToLowerInvariant());
                }
                else if (!hasVideo && string.Equals(codecType, "video", StringComparison.OrdinalIgnoreCase) && !IsAttachedPicture(streamElement))
                {
                    hasVideo = true;
                    videoCodec = codecName?.ToLowerInvariant();
                    videoSampleAspectRatio = ParseFrameRate(GetStringValue(streamElement, "sample_aspect_ratio")?.Replace(':', '/')) ?? 1;
                    if (double.TryParse(GetStringValue(streamElement, "start_time"), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedStart))
                        videoStartSeconds = parsedStart;
                    videoPixelFormat = GetStringValue(streamElement, "pix_fmt");
                    videoFieldOrder = GetStringValue(streamElement, "field_order");
                    videoColorSpace = GetStringValue(streamElement, "color_space");
                    videoColorTransfer = GetStringValue(streamElement, "color_transfer");
                    videoColorPrimaries = GetStringValue(streamElement, "color_primaries");
                    videoColorRange = GetStringValue(streamElement, "color_range");
                    if (streamElement.TryGetProperty("side_data_list", out var colorSideData) && colorSideData.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var data in colorSideData.EnumerateArray())
                        {
                            var mastering = ParseFrameRate(GetStringValue(data, "max_luminance"));
                            var content = ParseFrameRate(GetStringValue(data, "max_content"));
                            foreach (var peak in new[] { mastering, content })
                                if (peak is >= 100 and <= 10000) videoPeakLuminanceNits = Math.Max(videoPeakLuminanceNits ?? 0, peak.Value);
                        }
                    }
                    videoProfile = GetStringValue(streamElement, "profile");
                    videoBitDepth = TryParseBitDepth(GetStringValue(streamElement, "bits_per_raw_sample"));
                    if (long.TryParse(GetStringValue(streamElement, "bit_rate"), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out var parsedVideoBitRate) && parsedVideoBitRate > 0)
                        videoBitRate = parsedVideoBitRate;
                    rotationDegrees = TryGetRotationDegrees(streamElement);

                    if (streamElement.TryGetProperty("width", out var widthElement))
                    {
                        videoWidth = widthElement.GetInt32();
                    }

                    if (streamElement.TryGetProperty("height", out var heightElement))
                    {
                        videoHeight = heightElement.GetInt32();
                    }

                    if (streamElement.TryGetProperty("avg_frame_rate", out var avgFrameRateElement))
                    {
                        videoFrameRate = ParseFrameRate(avgFrameRateElement.GetString());
                    }

                    if (videoFrameRate is null &&
                        streamElement.TryGetProperty("r_frame_rate", out var frameRateElement))
                    {
                        videoFrameRate = ParseFrameRate(frameRateElement.GetString());
                    }

                    if (streamElement.TryGetProperty("nb_frames", out var frameCountElement) &&
                        long.TryParse(frameCountElement.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedFrameCount) &&
                        parsedFrameCount > 0)
                    {
                        videoFrameCount = parsedFrameCount;
                    }

                    videoStreamDurationSeconds = stream.DurationSeconds;
                }
            }

            TimeSpan? duration = null;
            var formatStartSeconds = 0d;
            if (document.RootElement.TryGetProperty("format", out var formatStartElement) &&
                double.TryParse(GetStringValue(formatStartElement, "start_time"), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsedFormatStart))
                formatStartSeconds = parsedFormatStart;
            if (document.RootElement.TryGetProperty("format", out var formatElement) &&
                formatElement.TryGetProperty("duration", out var durationElement))
            {
                var durationText = durationElement.GetString();
                if (!string.IsNullOrWhiteSpace(durationText) &&
                    double.TryParse(durationText, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) &&
                    seconds > 0)
                {
                    duration = TimeSpan.FromSeconds(seconds);
                }
            }

            var durationSeconds = duration?.TotalSeconds ?? videoStreamDurationSeconds;
            if (string.Equals(videoColorTransfer, "smpte2084", StringComparison.OrdinalIgnoreCase))
            {
                // HDR10 SEI commonly lives on decoded frames, rather than stream side
                // data. Read only a bounded initial packet window, never scan the file.
                var framePeak = await TryReadHdrPeakAsync(executablePath, inputPath, cancellationToken).ConfigureAwait(false);
                if (framePeak is not null) videoPeakLuminanceNits = Math.Max(videoPeakLuminanceNits ?? 0, framePeak.Value);
            }
            var hasExactVideoFrameCount = videoFrameCount.HasValue;
            if (videoFrameCount is null &&
                videoFrameRate is not null &&
                durationSeconds is not null &&
                durationSeconds.Value > 0)
            {
                var estimatedFrameCount = (long)Math.Round(videoFrameRate.Value * durationSeconds.Value);
                if (estimatedFrameCount > 0)
                {
                    videoFrameCount = estimatedFrameCount;
                }
            }

            return new MediaProbeAttemptResult(new MediaProbeResult(
                duration,
                audioCodecs.Count > 0,
                hasVideo,
                videoWidth,
                videoHeight,
                videoCodec,
                videoFrameRate,
                videoFrameCount,
                audioCodecs,
                subtitleCodecs,
                streams)
            {
                PrimaryAudioSampleRate = primaryAudioSampleRate,
                PrimaryAudioChannels = primaryAudioChannels,
                RotationDegrees = rotationDegrees,
                VideoPixelFormat = videoPixelFormat,
                VideoFieldOrder = videoFieldOrder,
                VideoColorSpace = videoColorSpace,
                VideoColorTransfer = videoColorTransfer,
                VideoColorPrimaries = videoColorPrimaries,
                VideoColorRange = videoColorRange,
                VideoPeakLuminanceNits = videoPeakLuminanceNits,
                VideoProfile = videoProfile,
                VideoBitDepth = videoBitDepth,
                VideoBitRate = videoBitRate,
                VideoDurationSeconds = videoStreamDurationSeconds,
                HasExactVideoFrameCount = hasExactVideoFrameCount,
                VideoStartSeconds = videoStartSeconds,
                FormatStartSeconds = formatStartSeconds,
                VideoSampleAspectRatio = videoSampleAspectRatio,
                Chapters = includeChapters ? ReadChapters(document.RootElement) : []
            }, null);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            _logger.Log($"ffprobe parse failed: {ex.Message}");
            return new MediaProbeAttemptResult(null, ConversionActionHelper.GetFriendlyProbeError(result.StandardError));
        }
    }

    private static List<MediaChapter> ReadChapters(JsonElement root)
    {
        var chapters = new List<MediaChapter>();
        if (!root.TryGetProperty("chapters", out var entries)) return chapters;
        foreach (var entry in entries.EnumerateArray())
        {
            if (!double.TryParse(GetStringValue(entry, "start_time"), NumberStyles.Float, CultureInfo.InvariantCulture, out var start) ||
                !double.TryParse(GetStringValue(entry, "end_time"), NumberStyles.Float, CultureInfo.InvariantCulture, out var end) ||
                !double.IsFinite(start) || !double.IsFinite(end) || end <= start)
                continue;

            var tags = new Dictionary<string, string>();
            if (entry.TryGetProperty("tags", out var metadata))
            {
                foreach (var tag in metadata.EnumerateObject())
                    tags[tag.Name] = tag.Value.GetString() ?? string.Empty;
            }
            chapters.Add(new MediaChapter(start, end, tags));
        }
        return chapters;
    }

    internal async Task<int?> CountVideoFramesAsync(string executable, string path, CancellationToken token)
    {
        var result = await RunProbeAsync(executable, ["-v", "error", "-select_streams", "V:0",
            "-count_frames", "-show_entries", "stream=nb_read_frames", "-of", "default=nw=1:nk=1", path], token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return result.Success && int.TryParse(result.Output.Trim(), out var frames) && frames > 0 ? frames : null;
    }

    internal async Task<bool> HasDecodableVideoFrameAsync(string executable, string path, CancellationToken token)
    {
        var result = await RunProbeAsync(executable, ["-v", "error", "-threads", "2",
            "-select_streams", "V:0", "-read_intervals", "%+#32", "-count_frames",
            "-show_entries", "stream=nb_read_frames", "-of", "default=nw=1:nk=1", path], token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        return result.Success && int.TryParse(result.Output.Trim(), out var frames) && frames > 0;
    }

    private async Task<double?> TryReadHdrPeakAsync(string executable, string source, CancellationToken token)
    {
        var result = await RunProbeAsync(executable, ["-v", "error", "-threads", "2", "-select_streams", "V:0",
            "-read_intervals", "%+#32", "-show_frames", "-show_entries", "frame_side_data=max_luminance,max_content", "-of", "json", source], token).ConfigureAwait(false);
        if (!result.Success) return null; // The color policy reports its nominal fallback.
        try
        {
            using var document = JsonDocument.Parse(result.Output);
            double? peak = null;
            if (document.RootElement.TryGetProperty("frames", out var frames))
                foreach (var frame in frames.EnumerateArray())
                    if (frame.TryGetProperty("side_data_list", out var dataList))
                        foreach (var data in dataList.EnumerateArray())
                            foreach (var name in new[] { "max_luminance", "max_content" })
                                if (ParseFrameRate(GetStringValue(data, name)) is double value && value is >= 100 and <= 10000)
                                    peak = Math.Max(peak ?? 0, value);
            return peak;
        }
        catch (JsonException) { return null; }
    }

    public async Task<(JoinVideoProbeResult? Probe, string? Error)> TryProbeJoinVideoAsync(
        string executablePath,
        string inputPath,
        CancellationToken cancellationToken)
    {
        var arguments = new[]
        {
            "-v", "error",
            "-show_data",
            "-show_entries", "format=format_name,duration,start_time:stream=index,codec_type,codec_name,codec_tag_string,profile,level,width,height,pix_fmt,color_space,color_transfer,color_primaries,color_range,field_order,time_base,avg_frame_rate,r_frame_rate,sample_aspect_ratio,start_time,sample_fmt,sample_rate,channels,channel_layout,extradata:stream_disposition=attached_pic:stream_tags=rotate:stream_side_data=rotation,displaymatrix",
            "-of", "json",
            inputPath
        };

        var result = await RunProbeAsync(executablePath, arguments, cancellationToken).ConfigureAwait(false);
        if (!result.Success || string.IsNullOrWhiteSpace(result.Output))
        {
            return (null, ConversionActionHelper.GetFriendlyProbeError(result.StandardError));
        }

        try
        {
            using var document = JsonDocument.Parse(result.Output);
            var root = document.RootElement;
            if (!root.TryGetProperty("streams", out var streamsElement) || streamsElement.ValueKind != JsonValueKind.Array)
            {
                return (null, ConversionActionHelper.GetFriendlyProbeError(result.StandardError));
            }

            JoinVideoStreamInfo? video = null;
            JoinAudioStreamInfo? audio = null;
            var videoStreamIndex = 0;
            var videoStreamCount = 0;
            var audioStreamCount = 0;
            var otherStreamCount = 0;

            foreach (var stream in streamsElement.EnumerateArray())
            {
                var type = GetStringValue(stream, "codec_type") ?? string.Empty;
                if (string.Equals(type, "video", StringComparison.OrdinalIgnoreCase) && !IsAttachedPicture(stream))
                {
                    videoStreamCount++;
                    if (video is null)
                    {
                        videoStreamIndex = GetPositiveInt(stream, "index");
                        video = new JoinVideoStreamInfo(
                            GetStringValue(stream, "codec_name"),
                            GetStringValue(stream, "codec_tag_string"),
                            GetStringValue(stream, "profile"),
                            GetStringValue(stream, "level"),
                            GetPositiveInt(stream, "width"),
                            GetPositiveInt(stream, "height"),
                            GetStringValue(stream, "pix_fmt"),
                            GetStringValue(stream, "color_space"),
                            GetStringValue(stream, "color_transfer"),
                            GetStringValue(stream, "color_primaries"),
                            GetStringValue(stream, "color_range"),
                            GetStringValue(stream, "field_order"),
                            GetStringValue(stream, "time_base"),
                            GetFrameRateSignature(stream),
                            GetStringValue(stream, "sample_aspect_ratio"),
                            GetStringValue(stream, "start_time"),
                            ComputeDataHash(GetStringValue(stream, "extradata")),
                            TryGetRotationDegrees(stream))
                        {
                            DisplayMatrix = ReadDisplayMatrix(stream)
                        };
                    }

                    continue;
                }

                if (string.Equals(type, "audio", StringComparison.OrdinalIgnoreCase))
                {
                    audioStreamCount++;
                    if (audio is null)
                    {
                        audio = new JoinAudioStreamInfo(
                            GetStringValue(stream, "codec_name"),
                            GetStringValue(stream, "codec_tag_string"),
                            GetStringValue(stream, "profile"),
                            GetStringValue(stream, "sample_fmt"),
                            GetStringValue(stream, "sample_rate"),
                            GetPositiveInt(stream, "channels"),
                            GetStringValue(stream, "channel_layout"),
                            GetStringValue(stream, "time_base"),
                            GetStringValue(stream, "start_time"),
                            ComputeDataHash(GetStringValue(stream, "extradata")));
                    }

                    continue;
                }

                otherStreamCount++;
            }

            var formatName = default(string);
            TimeSpan? duration = null;
            string? formatStart = null;
            if (root.TryGetProperty("format", out var formatElement))
            {
                formatName = GetStringValue(formatElement, "format_name");
                formatStart = GetStringValue(formatElement, "start_time");
                var durationValue = GetStringValue(formatElement, "duration");
                if (double.TryParse(durationValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && seconds > 0d)
                {
                    duration = TimeSpan.FromSeconds(seconds);
                }
            }

            return (new JoinVideoProbeResult(
                duration,
                formatName,
                videoStreamCount,
                audioStreamCount,
                otherStreamCount,
                video,
                audio) { FormatStartTime = formatStart, VideoStreamIndex = videoStreamIndex }, null);
        }
        catch (Exception ex)
        {
            _logger.Log($"FfprobeRunner: Join Videos probe parse failed: {ex.Message}");
            return (null, ConversionActionHelper.GetFriendlyProbeError(result.StandardError));
        }
    }

    public async Task<(MediaInfoData? Data, string? Error)> TryProbeMediaInfoAsync(
        string executablePath,
        string inputPath,
        long fileSize,
        CancellationToken cancellationToken)
    {
        var arguments = new[]
        {
            "-v",
            "quiet",
            "-print_format",
            "json",
            "-show_streams",
            "-show_format",
            inputPath
        };

        var result = await RunProbeAsync(executablePath, arguments, cancellationToken).ConfigureAwait(false);
        if (!result.Success || string.IsNullOrWhiteSpace(result.Output))
        {
            _logger.Log($"FfprobeRunner: media info ffprobe failed. {result.StandardError}");
            return (null, "Impossible de lire les informations du fichier.");
        }

        try
        {
            return (ParseMediaInfoData(result.Output, fileSize), null);
        }
        catch (Exception ex)
        {
            _logger.Log($"FfprobeRunner: media info parse error: {ex.Message}");
            return (null, "Impossible d'analyser les informations du fichier.");
        }
    }

    private static MediaInfoData ParseMediaInfoData(string json, long fileSize)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        string? formatName = null;
        string? formatLongName = null;
        string? bitRate = null;
        string? duration = null;
        string? tagEncoder = null;
        string? tagCreationTime = null;
        var videoStreams = new List<MediaInfoVideoStream>();
        var audioStreams = new List<MediaInfoAudioStream>();

        if (root.TryGetProperty("format", out var fmt))
        {
            formatName = GetMediaInfoString(fmt, "format_name");
            formatLongName = GetMediaInfoString(fmt, "format_long_name");
            bitRate = GetMediaInfoString(fmt, "bit_rate");
            duration = GetMediaInfoString(fmt, "duration");

            if (fmt.TryGetProperty("tags", out var tags))
            {
                tagEncoder = GetMediaInfoString(tags, "encoder");
                tagCreationTime = GetMediaInfoString(tags, "creation_time");
            }
        }

        if (root.TryGetProperty("streams", out var streams))
        {
            foreach (var stream in streams.EnumerateArray())
            {
                var codecType = GetMediaInfoString(stream, "codec_type");
                var index = stream.TryGetProperty("index", out var idx) ? idx.GetInt32() : 0;

                if (string.Equals(codecType, "video", StringComparison.OrdinalIgnoreCase))
                {
                    int? width = null;
                    int? height = null;

                    if (stream.TryGetProperty("width", out var w) &&
                        w.ValueKind == JsonValueKind.Number &&
                        w.GetInt32() > 0)
                    {
                        width = w.GetInt32();
                    }

                    if (stream.TryGetProperty("height", out var h) &&
                        h.ValueKind == JsonValueKind.Number &&
                        h.GetInt32() > 0)
                    {
                        height = h.GetInt32();
                    }

                    string? tagLanguage = null;
                    string? tagStreamEncoder = null;
                    string? tagStreamCreationTime = null;

                    if (stream.TryGetProperty("tags", out var vtags))
                    {
                        tagLanguage = GetMediaInfoString(vtags, "language");
                        tagStreamEncoder = GetMediaInfoString(vtags, "encoder");
                        tagStreamCreationTime = GetMediaInfoString(vtags, "creation_time");
                    }

                    videoStreams.Add(new MediaInfoVideoStream
                    {
                        Index = index,
                        CodecName = GetMediaInfoString(stream, "codec_name"),
                        CodecTagString = GetMediaInfoString(stream, "codec_tag_string"),
                        Profile = GetMediaInfoString(stream, "profile"),
                        Width = width,
                        Height = height,
                        DisplayAspectRatio = GetMediaInfoString(stream, "display_aspect_ratio"),
                        PixFmt = GetMediaInfoString(stream, "pix_fmt"),
                        BitsPerRawSample = GetMediaInfoString(stream, "bits_per_raw_sample"),
                        ColorRange = GetMediaInfoString(stream, "color_range"),
                        ColorSpace = GetMediaInfoString(stream, "color_space"),
                        AvgFrameRate = GetMediaInfoString(stream, "avg_frame_rate"),
                        BitRate = GetMediaInfoString(stream, "bit_rate"),
                        TagLanguage = tagLanguage,
                        TagEncoder = tagStreamEncoder,
                        TagCreationTime = tagStreamCreationTime
                    });
                }
                else if (string.Equals(codecType, "audio", StringComparison.OrdinalIgnoreCase))
                {
                    string? tagLanguage = null;
                    string? tagStreamCreationTime = null;

                    if (stream.TryGetProperty("tags", out var atags))
                    {
                        tagLanguage = GetMediaInfoString(atags, "language");
                        tagStreamCreationTime = GetMediaInfoString(atags, "creation_time");
                    }

                    audioStreams.Add(new MediaInfoAudioStream
                    {
                        Index = index,
                        CodecName = GetMediaInfoString(stream, "codec_name"),
                        CodecTagString = GetMediaInfoString(stream, "codec_tag_string"),
                        BitRate = GetMediaInfoString(stream, "bit_rate"),
                        Channels = GetMediaInfoString(stream, "channels"),
                        ChannelLayout = GetMediaInfoString(stream, "channel_layout"),
                        SampleRate = GetMediaInfoString(stream, "sample_rate"),
                        TagLanguage = tagLanguage,
                        TagCreationTime = tagStreamCreationTime
                    });
                }
            }
        }

        return new MediaInfoData
        {
            FormatName = formatName,
            FormatLongName = formatLongName,
            BitRate = bitRate,
            Duration = duration,
            TagEncoder = tagEncoder,
            TagCreationTime = tagCreationTime,
            FileSize = fileSize,
            VideoStreams = videoStreams,
            AudioStreams = audioStreams
        };
    }

    private static string? GetMediaInfoString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind switch
        {
            JsonValueKind.String => string.IsNullOrWhiteSpace(value.GetString()) ? null : value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
    }

    private static double? ParseFrameRate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Equals("0/0", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var parts = value.Split('/');
        if (parts.Length == 2 &&
            double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var numerator) &&
            double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var denominator) &&
            numerator > 0 &&
            denominator > 0)
        {
            return numerator / denominator;
        }

        if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var frameRate) &&
            frameRate > 0)
        {
            return frameRate;
        }

        return null;
    }

    private static string? GetStringValue(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return null;
        }

        return value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : value.ValueKind == JsonValueKind.Number
                ? value.GetRawText()
                : null;
    }

    private static bool IsAttachedPicture(JsonElement stream) =>
        stream.TryGetProperty("disposition", out var disposition) && GetPositiveInt(disposition, "attached_pic") != 0;

    private static int GetPositiveInt(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var value))
        {
            return 0;
        }

        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) && number > 0)
        {
            return number;
        }

        return int.TryParse(GetStringValue(element, propertyName), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed > 0
            ? parsed
            : 0;
    }

    private static string? GetFrameRateSignature(JsonElement stream)
    {
        var average = GetStringValue(stream, "avg_frame_rate");
        if (!string.IsNullOrWhiteSpace(average) && !string.Equals(average, "0/0", StringComparison.Ordinal))
        {
            return average;
        }

        var real = GetStringValue(stream, "r_frame_rate");
        return !string.IsNullOrWhiteSpace(real) && !string.Equals(real, "0/0", StringComparison.Ordinal)
            ? real
            : null;
    }

    private static string? ComputeDataHash(string? data)
    {
        if (string.IsNullOrWhiteSpace(data))
        {
            return null;
        }

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(data));
        return Convert.ToHexString(bytes);
    }

    private static int? TryParseBitDepth(string? value)
    {
        if (!string.IsNullOrWhiteSpace(value) &&
            int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedBitDepth) &&
            parsedBitDepth > 0)
        {
            return parsedBitDepth;
        }

        return null;
    }

    private static double? ReadStreamDuration(JsonElement stream, double start)
    {
        if (double.TryParse(GetStringValue(stream, "duration"), NumberStyles.Float, CultureInfo.InvariantCulture, out var duration) &&
            double.IsFinite(duration) && duration > 0)
            return duration;

        if (!stream.TryGetProperty("tags", out var tags)) return null;

        // Matroska stores an end timestamp with nanosecond precision.
        var endTag = GetStringValue(tags, "DURATION");
        var dot = endTag?.IndexOf('.') ?? -1;
        if (dot >= 0 && endTag!.Length > dot + 8)
            endTag = endTag[..(dot + 8)];
        return TimeSpan.TryParse(endTag, CultureInfo.InvariantCulture, out var end) && end.TotalSeconds > start
            ? end.TotalSeconds - start
            : null;
    }

    private static string? ReadDisplayMatrix(JsonElement stream)
    {
        if (stream.TryGetProperty("side_data_list", out var sideData) && sideData.ValueKind == JsonValueKind.Array)
        {
            foreach (var entry in sideData.EnumerateArray())
                if (GetStringValue(entry, "displaymatrix") is { } matrix)
                    return matrix;
        }

        return null;
    }

    private static int TryGetRotationDegrees(JsonElement streamElement)
    {
        if (streamElement.TryGetProperty("side_data_list", out var sideDataList) &&
            sideDataList.ValueKind == JsonValueKind.Array)
        {
            foreach (var sideData in sideDataList.EnumerateArray())
            {
                if (sideData.TryGetProperty("rotation", out var rotationElement) &&
                    TryParseRotationDegrees(rotationElement, out var rotationFromSideData))
                {
                    return rotationFromSideData;
                }
            }
        }

        if (streamElement.TryGetProperty("tags", out var tagsElement) &&
            tagsElement.TryGetProperty("rotate", out var rotateElement) &&
            TryParseRotationDegrees(rotateElement, out var rotationFromTags))
        {
            return rotationFromTags;
        }

        return 0;
    }

    private static bool TryParseRotationDegrees(JsonElement rotationElement, out int rotationDegrees)
    {
        rotationDegrees = 0;
        return rotationElement.ValueKind switch
        {
            JsonValueKind.Number => rotationElement.TryGetInt32(out rotationDegrees),
            JsonValueKind.String => int.TryParse(rotationElement.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out rotationDegrees),
            _ => false
        };
    }

    public async Task<TimeSpan?> TryGetDurationAsync(
        string executablePath,
        string inputPath,
        CancellationToken cancellationToken)
    {
        var probeAttempt = await TryProbeMediaAsync(executablePath, inputPath, cancellationToken).ConfigureAwait(false);
        return probeAttempt.Probe?.Duration;
    }

    internal async Task<ProbeResult> RunProbeAsync(
        string executablePath,
        IReadOnlyCollection<string> arguments,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var process = new Process { StartInfo = CreateStartInfo(executablePath, arguments) };

        process.Start();

        var capture = await BoundedProcessCapture.ReadAsync(process,
            () => TryKill(process, "probe-stop"),
            () => WaitForExitAfterCancellationAsync(process), _probeTimeout, _captureLimit, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(capture.Error)) _logger.Log(capture.Error);
        return new ProbeResult(process.ExitCode == 0 && !capture.ExceededLimit && !capture.TimedOut, capture.Output, capture.Error.Trim());
    }

    private void TryKill(Process process, string reason)
    {
        try
        {
            _logger.Log($"FfprobeRunner: kill process requested. pid={TryGetProcessId(process)}, reason={reason}, hasExited={process.HasExited}.");
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            _logger.Log($"FfprobeRunner: kill process returned. pid={TryGetProcessId(process)}, reason={reason}, hasExited={process.HasExited}.");
        }
        catch (Exception ex)
        {
            _logger.Log($"FfprobeRunner: kill process failed. pid={TryGetProcessId(process)}, reason={reason}, error={ex}.");
        }
    }

    private async Task<bool> WaitForExitAfterCancellationAsync(Process process, Task? pendingWaitForExitTask = null)
    {
        _logger.Log($"FfprobeRunner: WaitForExitAsync started after cancellation. pid={TryGetProcessId(process)}.");
        var waitForExitTask = pendingWaitForExitTask ?? process.WaitForExitAsync();
        var completedTask = await Task.WhenAny(waitForExitTask, Task.Delay(5000)).ConfigureAwait(false);
        if (completedTask == waitForExitTask)
        {
            await waitForExitTask.ConfigureAwait(false);
            _logger.Log($"FfprobeRunner: WaitForExitAsync finished after cancellation. pid={TryGetProcessId(process)}, exitCode={process.ExitCode}.");
            return true;
        }

        _logger.Log($"FfprobeRunner: WaitForExitAsync timeout after cancellation — forcing kill. pid={TryGetProcessId(process)}.");
        TryKill(process, "post-cancellation-timeout");

        _logger.Log($"FfprobeRunner: WaitForExitAsync started after second kill. pid={TryGetProcessId(process)}.");
        completedTask = await Task.WhenAny(waitForExitTask, Task.Delay(5000)).ConfigureAwait(false);
        if (completedTask == waitForExitTask)
        {
            await waitForExitTask.ConfigureAwait(false);
            _logger.Log($"FfprobeRunner: WaitForExitAsync finished after second kill. pid={TryGetProcessId(process)}, exitCode={process.ExitCode}.");
            return true;
        }

        _logger.Log($"FfprobeRunner: WaitForExitAsync did not finish after second kill. pid={TryGetProcessId(process)}.");
        return false;
    }

    private static int TryGetProcessId(Process process)
    {
        try
        {
            return process.Id;
        }
        catch
        {
            return -1;
        }
    }

    internal sealed record ProbeResult(bool Success, string Output, string StandardError);
}

public sealed record MediaProbeAttemptResult(MediaProbeResult? Probe, string? ErrorMessage)
{
    public bool Success => Probe is not null;
}
