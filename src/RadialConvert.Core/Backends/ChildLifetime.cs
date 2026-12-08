using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace RadialConvert.Core.Backends;

internal static class ChildLifetime
{
    // Closing the final job handle (including on abrupt app termination) kills its tool processes.
    private static readonly Lazy<SafeFileHandle?> Job = new(Create);

    [StructLayout(LayoutKind.Sequential)]
    private struct Limits
    {
        public long PerProcessTime, PerJobTime;
        public uint Flags;
        public nuint MinimumWorkingSet, MaximumWorkingSet;
        public uint ActiveProcessLimit;
        public nuint Affinity;
        public uint Priority, Scheduling;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ExtendedLimits
    {
        public Limits Basic;
        public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes;
        public nuint ProcessMemory, JobMemory, PeakProcessMemory, PeakJobMemory;
    }

    [DllImport("kernel32.dll")] private static extern SafeFileHandle CreateJobObjectW(nint attributes, nint name);
    [DllImport("kernel32.dll")] private static extern bool SetInformationJobObject(SafeFileHandle job, int kind, ref ExtendedLimits limits, uint size);
    [DllImport("kernel32.dll")] private static extern bool AssignProcessToJobObject(SafeFileHandle job, SafeProcessHandle process);

    private static SafeFileHandle? Create()
    {
        var job = CreateJobObjectW(0, 0);
        var limits = new ExtendedLimits { Basic = new Limits { Flags = 0x2000 } };
        if (!job.IsInvalid && SetInformationJobObject(job, 9, ref limits, (uint)Marshal.SizeOf<ExtendedLimits>())) return job;
        job.Dispose();
        return null;
    }

    public static void Attach(Process process)
    {
        if (OperatingSystem.IsWindows() && Job.Value is { } job)
            AssignProcessToJobObject(job, process.SafeHandle);
    }
}
