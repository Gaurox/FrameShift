using System.ComponentModel;
using System.Runtime.InteropServices;
using FrameShift.Core.Actions;

namespace FrameShift.Core.Helpers;

/// <summary>Write in an exclusively owned workspace, then publish by a move without replacement.</summary>
internal sealed class OutputOperation : IDisposable
{
    private readonly string _desiredPath;
    private readonly bool _directory;
    private bool _disposed;
    private bool _retainWorkspace;

    private OutputOperation(string desiredPath, bool directory)
    {
        _desiredPath = Path.GetFullPath(desiredPath);
        _directory = directory;
        var parent = Path.GetDirectoryName(_desiredPath)!;
        for (var attempt = 0; ; attempt++)
        {
            WorkspacePath = Path.Combine(parent, $".frameshift-{Guid.NewGuid():N}");
            if (CreateDirectory(ToNativeDirectoryPath(WorkspacePath), IntPtr.Zero)) break;
            var error = Marshal.GetLastWin32Error();
            if (error == 183 && attempt < 9) continue;
            throw new IOException(L.Get("OutputOperation_Cannot_create_output_workspace_2754d3cb"), new Win32Exception(error));
        }
        var name = Path.GetFileName(_desiredPath);
        // The image2 muxer expands percent patterns in output filenames.
        WorkingPath = Path.Combine(WorkspacePath, directory ? "payload" : name.Replace('%', '_'));
    }

    public string WorkspacePath { get; }
    public string WorkingPath { get; }
    public string? PublishedPath { get; private set; }

    public static OutputOperation ForFile(string desiredPath) => new(desiredPath, false);
    public static OutputOperation ForDirectory(string desiredPath) => new(desiredPath, true);

    internal void RetainForUnconfirmedProcess()
    {
        _retainWorkspace = true;
        LogCleanupFailure($"Process termination was not confirmed; output workspace retained: {WorkspacePath}");
    }

    public string Publish(CancellationToken cancellationToken)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (PublishedPath is not null) throw new InvalidOperationException("Output already published.");
        var extension = _directory ? string.Empty : Path.GetExtension(_desiredPath);
        var basePath = _directory ? _desiredPath : _desiredPath[..^extension.Length];
        for (var index = 0; index < 1000; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var candidate = index == 0 ? _desiredPath : $"{basePath}_{index:000}{extension}";
            if (File.Exists(candidate) || Directory.Exists(candidate)) continue;
            try
            {
                if (_directory) Directory.Move(WorkingPath, candidate);
                else File.Move(WorkingPath, candidate, overwrite: false);
                PublishedPath = candidate;
                return candidate;
            }
            catch (IOException ex) when (IsDestinationCollision(ex))
            {
                // Only an actual Win32 destination collision can be retried.
            }
        }
        throw new IOException(MediaActionMessages.UniqueOutputPathExhaustedErrorKey);
    }

    private static bool IsDestinationCollision(IOException exception) =>
        (exception.HResult & 0xffff) is 80 or 183;

    private static string ToNativeDirectoryPath(string path)
    {
        // Unlike .NET file APIs, this P/Invoke needs the extended prefix for long Windows paths.
        if (path.Length < 248 || path.StartsWith(@"\\?\", StringComparison.Ordinal)) return path;
        return path.StartsWith(@"\\", StringComparison.Ordinal)
            ? @"\\?\UNC\" + path[2..]
            : @"\\?\" + path;
    }

    public static void NotifySaved(Action notification)
    {
        try { notification(); }
        catch (Exception ex) { LogCleanupFailure($"Output was saved; notification failed: {ex.Message}"); }
    }

    private static void LogCleanupFailure(string message)
    {
        try { Logging.AppLogger.LogStatic(message); }
        catch { /* Cleanup or notification must not hide a successful publication. */ }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_retainWorkspace) return;

        const int maxAttempts = 5;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                Directory.Delete(WorkspacePath, recursive: true);
                return;
            }
            catch (DirectoryNotFoundException)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (attempt == maxAttempts)
                {
                    LogCleanupFailure($"Output workspace cleanup failed: {ex.Message}");
                    return;
                }

                // Windows can briefly hold a partial output open after the media process exits.
                Thread.Sleep(100);
            }
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateDirectoryW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateDirectory(string path, IntPtr securityAttributes);
}
