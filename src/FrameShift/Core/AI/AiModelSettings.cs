using System;
using System.IO;
using System.Text.Json;
using FrameShift.Core.Logging;

namespace FrameShift.Core.AI;

/// <summary>
/// User preferences persisted in %LOCALAPPDATA%\FrameShift\config\settings.json.
/// Load() is tolerant: missing/corrupt file → defaults, never throws.
/// </summary>
public sealed class AiModelSettings
{
    private static readonly string DefaultConfigDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FrameShift", "config");

    internal const string ConfigDirectoryOverrideEnvironmentVariable = "FRAMESHIFT_CONFIG_DIRECTORY";

    public static string ConfigFilePath => Path.Combine(GetConfigDirectory(), "settings.json");

    private static readonly string DefaultModelsDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "FrameShift", "AI", "Models");

    internal static string DefaultModelsDirectoryPath => DefaultModelsDirectory;

    // Null/empty means "use default"
    public string? ModelsDirectory { get; set; }

    public static AiModelSettings Load()
    {
        try
        {
            if (!File.Exists(ConfigFilePath))
                return new AiModelSettings();

            string json;
            try { json = File.ReadAllText(ConfigFilePath, new System.Text.UTF8Encoding(false, true)); }
            catch (System.Text.DecoderFallbackException)
            {
                // Older Inno installers wrote paths in the Windows ANSI code page.
                var ansi = System.Text.CodePagesEncodingProvider.Instance.GetEncoding(0);
                if (ansi is null) throw;
                json = File.ReadAllText(ConfigFilePath, ansi);
            }
            var settings = JsonSerializer.Deserialize<AiModelSettings>(json);
            return settings ?? new AiModelSettings();
        }
        catch (Exception ex)
        {
            AppLogger.LogStatic($"AiModelSettings.Load: failed to read settings, using defaults. {ex.Message}");
            return new AiModelSettings();
        }
    }

    public bool Save()
    {
        try
        {
            var configFilePath = ConfigFilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(configFilePath)!);
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            var temporary = configFilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, json);
                File.Move(temporary, configFilePath, overwrite: true);
                return true;
            }
            finally { File.Delete(temporary); }
        }
        catch (Exception ex)
        {
            AppLogger.LogStatic($"AiModelSettings.Save: failed to write settings. {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Returns the effective models directory. Validates the custom path:
    /// if absent, empty, or not writable → falls back to the default path.
    /// </summary>
    public string GetEffectiveModelsDirectory()
    {
        if (!string.IsNullOrWhiteSpace(ModelsDirectory))
        {
            if (AiModelDirectorySafety.TryNormalizeCustomDirectory(ModelsDirectory, out var candidate) &&
                IsDirectoryUsable(candidate))
            {
                return candidate;
            }

            AppLogger.LogStatic(
                $"AiModelSettings: custom ModelsDirectory is unsafe or not usable, falling back to default.");
        }

        return DefaultModelsDirectory;
    }

    private static bool IsDirectoryUsable(string path)
    {
        try
        {
            using var lease = AiModelPathLease.Acquire(path, create: true);
            // Exclusive, handle-owned cleanup also preserves pre-existing/shared probe files.
            using var probe = new FileStream(
                Path.Combine(path, $".writetest-{Guid.NewGuid():N}"),
                FileMode.CreateNew, FileAccess.Write, FileShare.None,
                bufferSize: 1, FileOptions.DeleteOnClose);
            probe.WriteByte(0);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static string GetConfigDirectory()
    {
        var overrideDirectory = Environment.GetEnvironmentVariable(ConfigDirectoryOverrideEnvironmentVariable);
        return string.IsNullOrWhiteSpace(overrideDirectory)
            ? DefaultConfigDirectory
            : overrideDirectory;
    }
}
