using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace FrameShift.Core.AI.RemoveBackground;

// A Windows venv launcher spawns the actual Python interpreter. Joining the job in
// the worker covers both that interpreter and any subprocesses it creates.
internal sealed class BriaWorkerJob : IDisposable
{
    private readonly SafeFileHandle _handle;
    internal string Name { get; } = $@"Local\FrameShift.Bria3.{Guid.NewGuid():N}";

    internal BriaWorkerJob()
    {
        _handle = CreateJobObject(IntPtr.Zero, Name);
        if (_handle.IsInvalid)
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    internal void Stop()
    {
        if (!TerminateJobObject(_handle, 1))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    public void Dispose() => _handle.Dispose();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateJobObject(IntPtr attributes, string name);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TerminateJobObject(SafeFileHandle job, uint exitCode);
}
