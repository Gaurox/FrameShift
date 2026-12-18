using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Runtime.InteropServices;
using Xunit;

namespace FrameShift.Tests;

public sealed class ReleaseScriptTests
{
    [Theory]
    [InlineData("approved-app/FrameShift.runtimeconfig.json", "8.0.33", "8.0.31")]
    [InlineData("approved-worker/FrameShift.SubtitlesWorker.runtimeconfig.json", "8.0.33", "8.0.31")]
    [InlineData("approved-app/FrameShift.deps.json", "SixLabors.ImageSharp/4.1.2", "SixLabors.ImageSharp/3.1.12")]
    [InlineData("approved-app/FrameShift.deps.json", "System.Security.Cryptography.Pkcs/8.0.2", "System.Security.Cryptography.Pkcs/8.0.1")]
    [InlineData("approved-app/System.Security.Cryptography.Pkcs.dll", null, null)]
    [InlineData("approved-worker/FrameShift.SubtitlesWorker.deps.json", "8.0.33", "8.0.31")]
    [InlineData("approved-app/FrameShift.deps.json", "WindowsDesktop.App.Runtime.win-x64/8.0.33", "WindowsDesktop.App.Runtime.win-x64/8.0.31")]
    [InlineData("approved-app/coreclr.dll", null, null)]
    [InlineData("approved-worker/System.Private.CoreLib.dll", null, null)]
    [InlineData("approved-app/SixLabors.ImageSharp.dll", null, null)]
    [InlineData("approved-app/pdfium.dll", null, null)]
    [InlineData("approved-app/PDFiumCore.dll", null, null)]
    public void CanonicalRelease_UnsafeManagedPayloadStopsBeforeInno(string relativePath, string? oldValue, string? newValue)
    {
        using var fixture = new ReleaseFixture();
        var path = Path.Combine(fixture.Root, relativePath);
        if (oldValue is null) File.Delete(path);
        else File.WriteAllText(path, File.ReadAllText(path).Replace(oldValue, newValue));
        var result = fixture.Run();
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains(result.LogLines, line => line.StartsWith("dotnet publish ", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(result.LogLines, line => line.StartsWith("iscc ", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("approved-worker/coreclr.dll")]
    [InlineData("approved-app/System.Security.Cryptography.Pkcs.dll")]
    public void CanonicalRelease_ManifestCannotHideWrongRuntimeBinary(string relativePath)
    {
        using var fixture = new ReleaseFixture();
        File.WriteAllText(Path.Combine(fixture.Root, relativePath), "not an approved runtime binary");
        var result = fixture.Run();
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("Runtime binary version mismatch", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(result.LogLines, line => line.StartsWith("iscc ", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CanonicalRelease_CleanFixtureRestoresBeforeNoRestoreTests_CleansPublishAndBuildsFromCurrentPayload()
    {
        using var fixture = new ReleaseFixture();
        fixture.CreatePreviousPublishResidue();

        Assert.False(Directory.Exists(Path.Combine(fixture.Root, "obj")));

        var result = fixture.Run();

        Assert.True(
            result.ExitCode == 0,
            $"Canonical release failed unexpectedly.{Environment.NewLine}stdout:{Environment.NewLine}{result.StandardOutput}{Environment.NewLine}stderr:{Environment.NewLine}{result.StandardError}{Environment.NewLine}commands:{Environment.NewLine}{result.Log}");
        Assert.False(File.Exists(fixture.PreviousPublishResiduePath));
        Assert.True(File.Exists(fixture.InstallerPath));
        Assert.Contains($"/DPublishOutputDir={fixture.PublishDirectory}", result.Log, StringComparison.OrdinalIgnoreCase);

        var restoreLines = result.LogLines
            .Where(line => line.StartsWith("dotnet restore ", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Assert.Equal(7, restoreLines.Length);
        Assert.All(restoreLines, line => Assert.Contains("--locked-mode", line, StringComparison.OrdinalIgnoreCase));

        var testIndex = Array.FindIndex(result.LogLines, line => line.StartsWith("dotnet test ", StringComparison.OrdinalIgnoreCase));
        var publishIndex = Array.FindIndex(result.LogLines, line => line.StartsWith("dotnet publish ", StringComparison.OrdinalIgnoreCase));
        var lastRestoreIndex = Array.FindLastIndex(result.LogLines, line => line.StartsWith("dotnet restore ", StringComparison.OrdinalIgnoreCase));
        Assert.True(testIndex > lastRestoreIndex, "Release tests must run after all locked restores.");
        Assert.True(publishIndex > testIndex, "Publish must run only after Release tests pass.");
        Assert.Contains("--no-restore", result.LogLines[testIndex], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("--no-restore", result.LogLines[publishIndex], StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, result.LogLines.Count(line => line.StartsWith("dotnet test ", StringComparison.OrdinalIgnoreCase)));
        Assert.Contains(result.LogLines, line => line.Contains("verify-package", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CanonicalRelease_TestFailureStopsBeforePublish()
    {
        using var fixture = new ReleaseFixture { FailingStep = "test" };

        var result = fixture.Run();

        Assert.NotEqual(0, result.ExitCode);
        Assert.DoesNotContain(result.LogLines, line => line.StartsWith("dotnet publish ", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(result.LogLines, line => line.StartsWith("iscc ", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CanonicalRelease_NativeProbeFailureStopsBeforeInno()
    {
        using var fixture = new ReleaseFixture { FailingStep = "shell-test" };
        var result = fixture.Run();
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("Native menu fixture failure", result.StandardError);
        Assert.DoesNotContain(result.LogLines, line => line.StartsWith("iscc ", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CanonicalRelease_LanguageVerificationFailureStopsBeforeInno()
    {
        using var fixture = new ReleaseFixture { FailingStep = "languages" };
        var result = fixture.Run();
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains(result.LogLines, line => line.Contains("verify-package", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(result.LogLines, line => line.StartsWith("iscc ", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CanonicalRelease_PublishFailureStopsBeforeInno()
    {
        using var fixture = new ReleaseFixture { FailingStep = "publish" };

        var result = fixture.Run();

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains(result.LogLines, line => line.StartsWith("dotnet publish ", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(result.LogLines, line => line.StartsWith("iscc ", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CanonicalRelease_InnoFailureReturnsNonZero()
    {
        using var fixture = new ReleaseFixture { FailingStep = "inno" };

        var result = fixture.Run();

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains(result.LogLines, line => line.StartsWith("iscc ", StringComparison.OrdinalIgnoreCase));
        Assert.False(File.Exists(fixture.InstallerPath));
    }

    [Fact]
    public void CanonicalRelease_TamperedFfmpegPayloadStopsBeforeInno()
    {
        using var fixture = new ReleaseFixture { TamperFfmpegPayload = true };

        var result = fixture.Run();

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains(result.LogLines, line => line.StartsWith("dotnet publish ", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(result.LogLines, line => line.StartsWith("iscc ", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("SHA-256 mismatch", result.StandardError, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CanonicalRelease_MissingDistributionNoticeInPublishStopsBeforeInno()
    {
        using var fixture = new ReleaseFixture { OmitPublishedDistributionNotice = true };

        var result = fixture.Run();

        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains(result.LogLines, line => line.StartsWith("dotnet publish ", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(result.LogLines, line => line.StartsWith("iscc ", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("Publish distribution notice", result.StandardError, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void CanonicalRelease_MissingPdfiumLicenceStopsBeforeRestore()
    {
        using var fixture = new ReleaseFixture();
        File.Delete(Path.Combine(fixture.Root, "licenses/ocr/pdfium-native/LICENSE"));
        var result = fixture.Run();
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("Distribution notice source", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(result.LogLines, line => line.StartsWith("dotnet restore ", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CanonicalRelease_TamperedFfmpegArchiveStopsBeforeRestore()
    {
        using var fixture = new ReleaseFixture();
        File.WriteAllText(Path.Combine(fixture.Root, "src/FrameShift/Tools/ffmpeg/ffmpeg-tools.zip"), "tampered archive");
        var result = fixture.Run();
        Assert.NotEqual(0, result.ExitCode);
        Assert.Contains("SHA-256 mismatch", result.StandardError, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(result.LogLines, line => line.StartsWith("dotnet restore ", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void CanonicalRelease_ArchiveRestoresToolsForACleanCheckout()
    {
        using var fixture = new ReleaseFixture();
        File.Delete(Path.Combine(fixture.Root, "src/FrameShift/Tools/ffmpeg/ffmpeg.exe"));
        File.Delete(Path.Combine(fixture.Root, "src/FrameShift/Tools/ffmpeg/ffprobe.exe"));
        var result = fixture.Run();
        Assert.True(result.ExitCode == 0, result.StandardError);
        Assert.True(File.Exists(fixture.InstallerPath));
        Assert.True(File.Exists(Path.Combine(fixture.Root, "src/FrameShift/Tools/ffmpeg/ffmpeg.exe")));
        Assert.True(File.Exists(Path.Combine(fixture.Root, "src/FrameShift/Tools/ffmpeg/ffprobe.exe")));
    }

    private sealed class ReleaseFixture : IDisposable
    {
        private readonly string _toolsDirectory;
        private readonly string _logPath;
        private readonly string _fakeIsccPath;

        public ReleaseFixture()
        {
            Root = Path.Combine(Path.GetTempPath(), $"frameshift-release-script-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Root);
            _toolsDirectory = Path.Combine(Root, "tools");
            _logPath = Path.Combine(Root, "release-command.log");
            _fakeIsccPath = Path.Combine(_toolsDirectory, "fake-iscc.cmd");
            PublishDirectory = Path.Combine(Root, "publish", "FrameShift-win-x64");
            InstallerPath = Path.Combine(Root, "installer", "FrameShift_1.2.3_Setup.exe");
            PreviousPublishResiduePath = Path.Combine(PublishDirectory, "stale-from-previous-publish.txt");

            CreateRepositoryFixture();
            CreateFakeTools();
        }

        public string Root { get; }
        public string PublishDirectory { get; }
        public string InstallerPath { get; }
        public string PreviousPublishResiduePath { get; }
        public string? FailingStep { get; init; }
        public bool TamperFfmpegPayload { get; init; }
        public bool OmitPublishedDistributionNotice { get; init; }

        public void CreatePreviousPublishResidue()
        {
            Directory.CreateDirectory(PublishDirectory);
            File.WriteAllText(PreviousPublishResiduePath, "old publish residue");
        }

        public ReleaseResult Run()
        {
            var startInfo = new ProcessStartInfo(GetPowerShellPath())
            {
                WorkingDirectory = Root,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };
            startInfo.ArgumentList.Add("-NoProfile");
            startInfo.ArgumentList.Add("-ExecutionPolicy");
            startInfo.ArgumentList.Add("Bypass");
            startInfo.ArgumentList.Add("-File");
            startInfo.ArgumentList.Add(Path.Combine(Root, "build_installer.ps1"));
            startInfo.ArgumentList.Add("-AllowDirty");
            startInfo.ArgumentList.Add("-IsccPath");
            startInfo.ArgumentList.Add(_fakeIsccPath);
            startInfo.Environment["PATH"] = $"{_toolsDirectory};{Environment.GetEnvironmentVariable("PATH")}";
            startInfo.Environment["FRAMESHIFT_RELEASE_TEST_LOG"] = _logPath;
            startInfo.Environment["FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR"] = PublishDirectory;
            startInfo.Environment["FRAMESHIFT_RELEASE_TEST_INSTALLER"] = InstallerPath;
            startInfo.Environment["FRAMESHIFT_RELEASE_TEST_FAIL_STEP"] = FailingStep ?? string.Empty;
            startInfo.Environment["FRAMESHIFT_RELEASE_TEST_SOURCE_DIR"] = Path.Combine(Root, "src", "FrameShift");
            startInfo.Environment["FRAMESHIFT_RELEASE_TEST_TAMPER_FFMPEG"] = TamperFfmpegPayload ? "1" : "0";
            startInfo.Environment["FRAMESHIFT_RELEASE_TEST_ROOT"] = Root;
            startInfo.Environment["FRAMESHIFT_RELEASE_TEST_OMIT_NOTICE"] = OmitPublishedDistributionNotice ? "1" : "0";

            using var process = Process.Start(startInfo);
            Assert.NotNull(process);
            var standardOutput = process.StandardOutput.ReadToEnd();
            var standardError = process.StandardError.ReadToEnd();
            Assert.True(process.WaitForExit(30_000), "The release script test process timed out.");

            var logLines = File.Exists(_logPath) ? File.ReadAllLines(_logPath) : Array.Empty<string>();
            return new ReleaseResult(process.ExitCode, standardOutput, standardError, logLines);
        }

        public void Dispose()
        {
            if (Directory.Exists(Root))
            {
                Directory.Delete(Root, recursive: true);
            }
        }

        private void CreateRepositoryFixture()
        {
            File.Copy(FindRepositoryFile("build_installer.ps1"), Path.Combine(Root, "build_installer.ps1"));
            // Stub the native build boundary here; ShellMenuPayloadTests and the native COM
            // probe independently exercise its real verifier and implementation.
            WriteFile("tools/build/ShellMenu.ps1", """
                function Restore-ShellMenuProjects {
                    param([string]$RepositoryRoot)
                    foreach ($project in @('shell-production','shell-fixture','shell-probe')) {
                        Invoke-ExternalTool -FilePath 'dotnet' -Arguments @('restore', $project, '--locked-mode') -Step 'Native restore fixture'
                    }
                }
                function Publish-ShellMenuPayload {
                    param([string]$RepositoryRoot, [string]$PublishDirectory, [string]$Version)
                    if ($env:FRAMESHIFT_RELEASE_TEST_FAIL_STEP -eq 'shell-test') { throw 'Native menu fixture failure' }
                    $directory = Join-Path $PublishDirectory ('Shell/' + ('0' * 64))
                    New-Item -ItemType Directory -Path $directory -Force | Out-Null
                    @{ BuildId = ('0' * 64) } | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $directory 'component.json')
                }
                function Assert-ShellMenuPayload { param([string]$PublishDirectory, [string]$Version) }
                function Get-ShellMenuManifest {
                    param([string]$PublishDirectory)
                    Get-Item -LiteralPath (Join-Path $PublishDirectory ('Shell/' + ('0' * 64) + '/component.json'))
                }
                """);
            WriteFile("src\\FrameShift\\FrameShift.csproj", "<Project><PropertyGroup><Version>1.2.3</Version></PropertyGroup></Project>");
            CopyRepositoryFile("src\\FrameShift\\Tools\\ffmpeg\\ffmpeg.exe");
            CopyRepositoryFile("src\\FrameShift\\Tools\\ffmpeg\\ffprobe.exe");
            CopyRepositoryFile("src\\FrameShift\\Tools\\ffmpeg\\ffmpeg-tools.zip");
            CopyRepositoryFile("src\\FrameShift\\Workers\\Bria3\\INSTALL.txt");
            CopyRepositoryFile("src\\FrameShift\\Workers\\Bria3\\remove_background.py");
            WriteFile("src\\FrameShift.SubtitlesWorker\\FrameShift.SubtitlesWorker.csproj", "<Project />");
            WriteFile("tests\\FrameShift.Tests\\FrameShift.Tests.csproj", "<Project />");
            WriteFile("tests/FrameShift.LocalizationTool.Tests/FrameShift.LocalizationTool.Tests.csproj", "<Project />");
            WriteFile("tools/FrameShift.LocalizationTool/bin/Release/net8.0/FrameShift.LocalizationTool.dll", "language verifier fixture");
            WriteFile("docs\\CHANGELOG.md", "## 1.2.3");
            WriteFile("installer\\FrameShift.iss", "; fixture");
            CopyRepositoryFile("LICENSE");
            CopyRepositoryFile("THIRD_PARTY_NOTICES.md");
            CopyRepositoryFile("licenses/shell-native/LICENSE.txt");
            CopyRepositoryFile("licenses/shell-native/THIRD-PARTY-NOTICES.txt");
            CopyRepositoryFile("src\\FrameShift.SubtitlesWorker\\native-dml\\THIRD_PARTY_NOTICES.txt");
            CopyRepositoryFile("licenses\\subtitles-worker-native\\APACHE-2.0.txt");
            CopyRepositoryFile("licenses\\subtitles-worker-native\\DirectML-LICENSE.txt");
            CopyRepositoryFile("licenses\\subtitles-worker-native\\DirectML-THIRD_PARTY_NOTICES.txt");
            var ocrNotices = Path.GetDirectoryName(FindRepositoryFile("licenses/ocr/APACHE-2.0.txt"))!;
            foreach (var file in Directory.EnumerateFiles(ocrNotices, "*", SearchOption.AllDirectories))
                CopyRepositoryFile(Path.Combine("licenses/ocr", Path.GetRelativePath(ocrNotices, file)));
            CreateManagedPayloadFixture("approved-app", "FrameShift", desktop: true);
            CreateManagedPayloadFixture("approved-worker", "FrameShift.SubtitlesWorker", desktop: false);
        }

        private void CreateManagedPayloadFixture(string folder, string name, bool desktop)
        {
            var frameworks = new List<object> { new { name = "Microsoft.NETCore.App", version = "8.0.33" } };
            var libraries = new Dictionary<string, object>
            {
                ["runtimepack.Microsoft.NETCore.App.Runtime.win-x64/8.0.33"] = new { type = "runtimepack" }
            };
            if (desktop)
            {
                frameworks.Add(new { name = "Microsoft.WindowsDesktop.App", version = "8.0.33" });
                libraries["runtimepack.Microsoft.WindowsDesktop.App.Runtime.win-x64/8.0.33"] = new { type = "runtimepack" };
                libraries["SixLabors.ImageSharp/4.1.2"] = new { type = "package" };
                libraries["System.Security.Cryptography.Pkcs/8.0.2"] = new { type = "package" };
            }
            WriteFile($"{folder}\\{name}.runtimeconfig.json", JsonSerializer.Serialize(new
            {
                runtimeOptions = new { includedFrameworks = frameworks }
            }));
            WriteFile($"{folder}\\{name}.deps.json", JsonSerializer.Serialize(new
            {
                runtimeTarget = new { name = ".NETCoreApp,Version=v8.0/win-x64" }, libraries
            }));
            var runtime = RuntimeEnvironment.GetRuntimeDirectory();
            File.Copy(Path.Combine(runtime, "coreclr.dll"), Path.Combine(Root, folder, "coreclr.dll"));
            File.Copy(typeof(object).Assembly.Location, Path.Combine(Root, folder, "System.Private.CoreLib.dll"));
            if (desktop)
            {
                File.Copy(typeof(System.Windows.Forms.Form).Assembly.Location, Path.Combine(Root, folder, "System.Windows.Forms.dll"));
                File.Copy(Path.Combine(Path.GetDirectoryName(typeof(System.Windows.Forms.Form).Assembly.Location)!, "System.Security.Cryptography.Pkcs.dll"),
                    Path.Combine(Root, folder, "System.Security.Cryptography.Pkcs.dll"));
                File.Copy(Path.Combine(AppContext.BaseDirectory, "ReleaseFixtures", "SixLabors.ImageSharp.dll"), Path.Combine(Root, folder, "SixLabors.ImageSharp.dll"));
                foreach (var binary in new[] { "PDFiumCore.dll", "pdfium.dll", "YamlDotNet.dll", "Clipper2Lib.dll" })
                    WriteFile($"{folder}\\{binary}", "OCR payload fixture");
            }
        }

        private void CreateFakeTools()
        {
            Directory.CreateDirectory(_toolsDirectory);
            WriteBatchFile("git.cmd", new[]
            {
                "@echo off",
                "echo git %*>> \"%FRAMESHIFT_RELEASE_TEST_LOG%\"",
                "exit /b 0"
            });
            WriteBatchFile("dotnet.cmd", new[]
            {
                "@echo off",
                "echo dotnet %*>> \"%FRAMESHIFT_RELEASE_TEST_LOG%\"",
                "if /I \"%1\"==\"--version\" (echo 8.0.427 & exit /b 0)",
                "if /I \"%1\"==\"restore\" exit /b 0",
                "if /I \"%1\"==\"test\" goto test",
                "if /I \"%1\"==\"publish\" goto publish",
                "if /I \"%2\"==\"verify-package\" goto verifylanguages",
                "exit /b 2",
                ":verifylanguages",
                "if /I \"%FRAMESHIFT_RELEASE_TEST_FAIL_STEP%\"==\"languages\" exit /b 33",
                "exit /b 0",
                ":test",
                "if /I \"%FRAMESHIFT_RELEASE_TEST_FAIL_STEP%\"==\"test\" exit /b 31",
                "exit /b 0",
                ":publish",
                "if /I \"%FRAMESHIFT_RELEASE_TEST_FAIL_STEP%\"==\"publish\" exit /b 32",
                "mkdir \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\Tools\\ffmpeg\" 2>nul",
                "mkdir \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\Workers\\CreateSubtitlesWorker\" 2>nul",
                "mkdir \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\Workers\\Bria3\" 2>nul",
                "mkdir \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\licenses\\subtitles-worker-native\" 2>nul",
                "type nul > \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\FrameShift.exe\"",
                "copy /Y \"%FRAMESHIFT_RELEASE_TEST_SOURCE_DIR%\\Workers\\Bria3\\*\" \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\Workers\\Bria3\\\" >nul",
                "copy /Y \"%FRAMESHIFT_RELEASE_TEST_SOURCE_DIR%\\Tools\\ffmpeg\\ffmpeg.exe\" \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\Tools\\ffmpeg\\ffmpeg.exe\" >nul",
                "copy /Y \"%FRAMESHIFT_RELEASE_TEST_SOURCE_DIR%\\Tools\\ffmpeg\\ffprobe.exe\" \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\Tools\\ffmpeg\\ffprobe.exe\" >nul",
                "copy /Y \"%FRAMESHIFT_RELEASE_TEST_ROOT%\\LICENSE\" \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\licenses\\LICENSE\" >nul",
                "copy /Y \"%FRAMESHIFT_RELEASE_TEST_ROOT%\\THIRD_PARTY_NOTICES.md\" \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\licenses\\THIRD_PARTY_NOTICES.md\" >nul",
                "xcopy /E /I /Q /Y \"%FRAMESHIFT_RELEASE_TEST_ROOT%\\licenses\\ocr\" \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\licenses\\ocr\" >nul",
                "xcopy /E /I /Q /Y \"%FRAMESHIFT_RELEASE_TEST_ROOT%\\licenses\\shell-native\" \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\licenses\\shell-native\" >nul",
                "copy /Y \"%FRAMESHIFT_RELEASE_TEST_ROOT%\\src\\FrameShift.SubtitlesWorker\\native-dml\\THIRD_PARTY_NOTICES.txt\" \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\licenses\\subtitles-worker-native\\THIRD_PARTY_NOTICES.txt\" >nul",
                "copy /Y \"%FRAMESHIFT_RELEASE_TEST_ROOT%\\licenses\\subtitles-worker-native\\APACHE-2.0.txt\" \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\licenses\\subtitles-worker-native\\APACHE-2.0.txt\" >nul",
                "copy /Y \"%FRAMESHIFT_RELEASE_TEST_ROOT%\\licenses\\subtitles-worker-native\\DirectML-LICENSE.txt\" \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\licenses\\subtitles-worker-native\\DirectML-LICENSE.txt\" >nul",
                "if /I \"%FRAMESHIFT_RELEASE_TEST_OMIT_NOTICE%\"==\"1\" goto skipnotice",
                "copy /Y \"%FRAMESHIFT_RELEASE_TEST_ROOT%\\licenses\\subtitles-worker-native\\DirectML-THIRD_PARTY_NOTICES.txt\" \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\licenses\\subtitles-worker-native\\DirectML-THIRD_PARTY_NOTICES.txt\" >nul",
                ":skipnotice",
                "if /I \"%FRAMESHIFT_RELEASE_TEST_TAMPER_FFMPEG%\"==\"1\" echo tampered>> \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\Tools\\ffmpeg\\ffmpeg.exe\"",
                "type nul > \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\Workers\\CreateSubtitlesWorker\\FrameShift.SubtitlesWorker.exe\"",
                "copy /Y \"%FRAMESHIFT_RELEASE_TEST_ROOT%\\approved-app\\*\" \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\\" >nul",
                "copy /Y \"%FRAMESHIFT_RELEASE_TEST_ROOT%\\approved-worker\\*\" \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\Workers\\CreateSubtitlesWorker\\\" >nul",
                "exit /b 0"
            });
            WriteBatchFile("fake-iscc.cmd", new[]
            {
                "@echo off",
                "echo iscc %*>> \"%FRAMESHIFT_RELEASE_TEST_LOG%\"",
                "if /I \"%FRAMESHIFT_RELEASE_TEST_FAIL_STEP%\"==\"inno\" exit /b 41",
                "if exist \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\stale-from-previous-publish.txt\" exit /b 42",
                "if not exist \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\FrameShift.exe\" exit /b 43",
                "if not exist \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\Tools\\ffmpeg\\ffmpeg.exe\" exit /b 44",
                "if not exist \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\licenses\\LICENSE\" exit /b 46",
                "if not exist \"%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\\licenses\\subtitles-worker-native\\DirectML-THIRD_PARTY_NOTICES.txt\" exit /b 47",
                "echo %* | findstr /C:\"/DPublishOutputDir=%FRAMESHIFT_RELEASE_TEST_PUBLISH_DIR%\" >nul",
                "if errorlevel 1 exit /b 45",
                "echo fixture installer> \"%FRAMESHIFT_RELEASE_TEST_INSTALLER%\"",
                "exit /b 0"
            });
        }

        private void WriteBatchFile(string fileName, IEnumerable<string> lines)
        {
            File.WriteAllLines(Path.Combine(_toolsDirectory, fileName), lines);
        }

        private void WriteFile(string relativePath, string contents)
        {
            var path = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, contents);
        }

        private void CopyRepositoryFile(string relativePath)
        {
            var destination = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(FindRepositoryFile(relativePath), destination);
        }

        private static string GetPowerShellPath()
        {
            var path = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
            Assert.True(File.Exists(path), $"Windows PowerShell is required for release-script tests: {path}");
            return path;
        }

        private static string FindRepositoryFile(string relativePath)
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            {
                var candidate = Path.Combine(directory.FullName, relativePath);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            throw new FileNotFoundException($"Could not find repository file '{relativePath}'.");
        }
    }

    private sealed record ReleaseResult(int ExitCode, string StandardOutput, string StandardError, string[] LogLines)
    {
        public string Log => string.Join(Environment.NewLine, LogLines);
    }
}
