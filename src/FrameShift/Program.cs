using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
using FrameShift.Core.Actions;
using FrameShift.Core.FFprobe;
using FrameShift.Core.Helpers;
using FrameShift.Core.Logging;
using FrameShift.Windows.Forms;
using FrameShift.Windows.Helpers;

namespace FrameShift;

internal static partial class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // The elevated helper only updates menu captions. Do not initialize user
        // preferences, media actions or temporary-file cleanup in this process.
        if (ExplorerMenuLanguage.TryRunUpdateCommand(args, out var menuUpdateExitCode))
            return menuUpdateExitCode;

        if (args is ["--action-stdin"])
        {
            try
            {
                using var input = Console.OpenStandardInput();
                args = System.Text.Json.JsonSerializer.Deserialize<string[]>(input) ?? [];
                if (args.Length < 3 || args[0] != "--action" || args.Any(string.IsNullOrWhiteSpace))
                    return 1;
            }
            catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException)
            {
                AppLogger.LogStatic($"Invalid action selection: {ex.Message}");
                return 1;
            }
        }

        FrameShiftLanguage.Initialize();
        AppLogger.LogStatic($"DIAG BUILD ACTIVE - log path = {AppLogger.LogPath}");
        AppLogger.LogStatic($"Program: Main entered. baseDirectory={AppContext.BaseDirectory}, processPath={Environment.ProcessPath ?? "<null>"}, argsCount={args.Length}.");
        TryCleanOrphanedTempDirectories();
        var logger = new AppLogger();
        ApplicationConfiguration.Initialize();
        FrameShiftTheme.Initialize();

        var registry = ActionRegistry.CreateDefault();

        if (TryGetUiStartupPaths(args, out var startupPaths))
        {
            Application.Run(new MainForm(startupPaths));
            return 0;
        }

        if (args.Length > 0)
        {
            return RunCli(args, registry, logger);
        }

        Application.Run(new MainForm());
        return 0;
    }

    private static void TryCleanOrphanedTempDirectories()
    {
        // Guard: if another FrameShift instance is running it may own active temp dirs — skip entirely.
        try
        {
            if (Process.GetProcessesByName("FrameShift").Any(p => p.Id != Environment.ProcessId))
            {
                return;
            }
        }
        catch
        {
            return;
        }

        var cutoff = DateTime.UtcNow.AddHours(-24);
        var temp = Path.GetTempPath();

        // Explicit GUID-level session roots for each known action type.
        // Each root contains one subdirectory per run (named by Guid), not arbitrary content.
        var sessionRoots = new[]
        {
            Path.Combine(temp, "FrameShift", "CreateSubtitles"),
            Path.Combine(temp, "FrameShift", "RifeInterpolation"),
            Path.Combine(temp, "FrameShift", "UpscaleVideo"),
            Path.Combine(temp, "FrameShiftCutAudio"),
        };

        foreach (var root in sessionRoots)
        {
            try
            {
                if (!Directory.Exists(root))
                {
                    continue;
                }

                foreach (var dir in Directory.GetDirectories(root, "*", SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        if (Directory.GetLastWriteTimeUtc(dir) < cutoff)
                        {
                            Directory.Delete(dir, recursive: true);
                        }
                    }
                    catch
                    {
                        // best-effort: skip if inaccessible
                    }
                }
            }
            catch
            {
                // best-effort: do not disrupt startup on any I/O failure
            }
        }
    }

    private static bool TryGetUiStartupPaths(string[] args, out List<string> startupPaths)
    {
        startupPaths = new List<string>();
        if (args.Length == 0 || args.Any(arg => arg.StartsWith("--", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        startupPaths.AddRange(args.Where(arg => !string.IsNullOrWhiteSpace(arg)));
        NormalizeSplitInputPaths(startupPaths);
        if (startupPaths.Count == 0)
        {
            return false;
        }

        return startupPaths.All(path => File.Exists(path) || Directory.Exists(path));
    }

    private static int RunCli(string[] args, ActionRegistry registry, AppLogger logger)
    {
        if (!TryParseArguments(args, out var actionId, out var inputPaths, out var options, out var error))
        {
            ShowCliError(error ?? MediaActionMessages.UnsupportedCommandLine("FrameShift.exe --action <id> [--target <format>] [--profile <name>] <input-paths...>"));
            return 1;
        }

        if (!registry.TryGet(actionId, out var action))
        {
            ShowCliError(MediaActionMessages.UnknownAction(actionId));
            return 1;
        }

        if (inputPaths.Count == 0)
        {
            ShowCliError(MediaActionMessages.AtLeastOneInputPathRequired());
            return 1;
        }

        if (IsAiBatchAction(actionId))
        {
            return RunConversionBatch(registry, actionId, logger, inputPaths, options);
        }

        if (ShouldRunConversionBatch(actionId, options))
        {
            return RunConversionBatch(registry, actionId, logger, inputPaths, options);
        }

        if (actionId.Equals("media-info", StringComparison.OrdinalIgnoreCase))
        {
            return RunMediaInfo(inputPaths[0], logger);
        }

        if (actionId.Equals("convert-video", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureConvertVideoOptions(inputPaths, options))
            {
                return 0;
            }
        }

        if (actionId.Equals("convert-audio", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureConvertAudioOptions(inputPaths, options))
            {
                return 0;
            }
        }

        if (actionId.Equals("extract-audio", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureExtractAudioOptions(inputPaths, options))
            {
                return 0;
            }
        }

        if (actionId.Equals("add-subtitles-video", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureAddSubtitlesToVideoOptions(inputPaths, options, logger))
            {
                return 0;
            }
        }

        if (actionId.Equals("cut-audio", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureCutAudioOptions(inputPaths, options, logger))
            {
                return 0;
            }
        }

        if (actionId.Equals("cut-video", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureCutVideoOptions(inputPaths, options, logger, out var loopBatch))
            {
                return 0;
            }
            if (loopBatch is not null)
                return RunQueuedRequestsWithProgressForm(action, loopBatch, logger, "loop-candidates");
        }

        if (actionId.Equals("create-gif", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureCreateGifOptions(inputPaths, options, logger))
            {
                return 0;
            }
        }

        if (actionId.Equals("convert-image", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureConvertImageOptions(inputPaths, options))
            {
                return 0;
            }
        }

        if (actionId.Equals("change-pitch", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureChangePitchOptions(inputPaths, options, logger))
            {
                return 0;
            }
        }

        if (actionId.Equals("change-audio-speed", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureChangeAudioSpeedOptions(inputPaths, options, logger))
            {
                return 0;
            }
        }

        if (actionId.Equals("change-video-speed", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureChangeVideoSpeedOptions(inputPaths, options, logger))
            {
                return 0;
            }
        }

        if (actionId.Equals("convert-to-icon", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureConvertToIconOptions(inputPaths, options, logger))
            {
                return 0;
            }
        }

        if (actionId.Equals("crop-video", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureCropVideoOptions(inputPaths, options, logger))
            {
                return 0;
            }
        }

        if (actionId.Equals("crop-image", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureCropImageOptions(inputPaths, options, logger))
            {
                return 0;
            }
        }

        if (actionId.Equals("rotate-flip-image", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureRotateFlipImageOptions(inputPaths, options, logger))
            {
                return 0;
            }
        }

        if (actionId.Equals("rotate-flip-video", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureRotateFlipVideoOptions(inputPaths, options, logger))
            {
                return 0;
            }
        }

        if (actionId.Equals("interpolate-video", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureInterpolateVideoOptions(inputPaths, options, logger))
            {
                return 0;
            }
        }

        if (actionId.Equals("interpolate-video-rife", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureRifeInterpolateVideoOptions(inputPaths, options, logger))
            {
                return 0;
            }

            if (!EnsureRifeInterpolateModelReady(logger, options))
            {
                logger.Log("Program: RIFE Interpolate Video preflight exited before progress window opened.");
                return 0;
            }
        }

        if (actionId.Equals("resize-video", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureResizeVideoOptions(inputPaths, options, logger))
            {
                return 0;
            }
        }

        if (actionId.Equals("balance-volume", StringComparison.OrdinalIgnoreCase))
        {
            if (options.TryGetValue(BalanceVolumeSettings.OptionKey, out var intensity))
            {
                if (!BalanceVolumeSettings.TryParse(intensity, out _))
                {
                    ShowCliError(L.Get("BalanceVolume_InvalidIntensity"));
                    return 1;
                }
            }
            else
            {
                using var picker = new BalanceVolumeForm();
                if (picker.ShowDialog() != DialogResult.OK) return 0;
                options[BalanceVolumeSettings.OptionKey] = picker.SelectedIntensity;
            }
        }

        if (actionId.Equals("compress-video", StringComparison.OrdinalIgnoreCase) ||
            actionId.Equals("compress-audio", StringComparison.OrdinalIgnoreCase) ||
            actionId.Equals("compress-image", StringComparison.OrdinalIgnoreCase))
        {
            // Headless path: all required options were supplied via CLI — validate and run directly.
            var looksHeadless = IsHeadlessCompressionInvocation(actionId, options);

            if (!looksHeadless)
            {
                return RunCompressBatch(actionId, action, inputPaths, logger);
            }

            // Headless: fall through to original Ensure* validation below.
            if (actionId.Equals("compress-video", StringComparison.OrdinalIgnoreCase))
            {
                if (!EnsureCompressVideoOptions(inputPaths, options, logger)) return 1;
            }
            else if (actionId.Equals("compress-audio", StringComparison.OrdinalIgnoreCase))
            {
                if (!EnsureCompressAudioOptions(inputPaths, options, logger)) return 1;
            }
            else
            {
                if (!EnsureCompressImageOptions(inputPaths, options, logger)) return 1;
            }
        }

        if (actionId.Equals("resize-image", StringComparison.OrdinalIgnoreCase))
        {
            if (!EnsureResizeImageOptions(inputPaths, options, logger))
            {
                return 0;
            }
        }

        if (actionId.Equals("image-to-pdf", StringComparison.OrdinalIgnoreCase))
        {
            return RunImageToPdf(action, inputPaths, options, logger);
        }

        if (actionId.Equals("join-videos", StringComparison.OrdinalIgnoreCase))
        {
            return RunJoinVideos(action, inputPaths, options, logger);
        }

        if (actionId.Equals("remove-object", StringComparison.OrdinalIgnoreCase))
        {
            return RunRemoveObject(inputPaths[0], logger);
        }

        return RunQueuedActionWithProgressForm(action, inputPaths, options, logger, "single-run");
    }

    private static int RunMediaInfo(string inputPath, AppLogger logger)
    {
        if (!File.Exists(inputPath))
        {
            ShowCliError(MediaActionMessages.InputFileNotFound(inputPath));
            return 1;
        }

        var toolLocator = new ToolLocator();
        var ffprobePath = toolLocator.ResolveFfprobePath();

        if (!File.Exists(ffprobePath))
        {
            ShowCliError(L.Get("Program_ffprobe_not_found_Check_your_FrameSh_3eb454df"));
            return 1;
        }

        var fileInfo = new FileInfo(inputPath);
        var probeRunner = new FfprobeRunner(logger);
        var (data, error) = probeRunner
            .TryProbeMediaInfoAsync(ffprobePath, inputPath, fileInfo.Length, CancellationToken.None)
            .GetAwaiter()
            .GetResult();

        if (data is null)
        {
            ShowCliError(error ?? MediaActionMessages.ProbeFailed());
            return 1;
        }

        var report = MediaInfoFormatter.Build(data, fileInfo);

        using var form = new MediaInfoForm(report.Text, report.Kind, fileInfo.Name);
        form.ShowDialog();
        return 0;
    }
}
