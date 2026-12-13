using System.Runtime.InteropServices;
using TestEnvironment.Core.Abstractions;
using TestEnvironment.Core.Models;

namespace TestEnvironment.Core.Infrastructure;

public sealed class WindowsDiagnosticsProvider
    : IWindowsDiagnosticsProvider
{
    public bool TryGetCpuCounters(out CpuCounters counters)
    {
        counters = default;

        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            if (!GetSystemTimes(
                out var idle,
                out var kernel,
                out var user))
            {
                return false;
            }

            // Windows kernel time includes idle time.
            var kernelTicks = kernel.ToUInt64();
            var userTicks = user.ToUInt64();

            if (ulong.MaxValue - kernelTicks < userTicks)
                return false;

            var total = kernelTicks + userTicks;
            var idleValue = idle.ToUInt64();

            if (total == 0 || idleValue > total)
                return false;

            counters = new CpuCounters(total, idleValue);
            return true;
        }
        catch (Exception ex) when (
            ex is DllNotFoundException or
            EntryPointNotFoundException or
            BadImageFormatException)
        {
            return false;
        }
    }

    public bool TryGetMemoryInformation(
        out long totalBytes,
        out long availableBytes)
    {
        totalBytes = 0;
        availableBytes = 0;

        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            var status = new MemoryStatusEx
            {
                Length = (uint)Marshal.SizeOf<MemoryStatusEx>()
            };

            if (!GlobalMemoryStatusEx(ref status))
                return false;

            if (status.TotalPhysical == 0 ||
                status.TotalPhysical > (ulong)long.MaxValue ||
                status.AvailablePhysical > status.TotalPhysical)
            {
                return false;
            }

            totalBytes = (long)status.TotalPhysical;
            availableBytes = (long)status.AvailablePhysical;

            return true;
        }
        catch (Exception ex) when (
            ex is DllNotFoundException or
            EntryPointNotFoundException or
            BadImageFormatException)
        {
            return false;
        }
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(
        out NativeFileTime idleTime,
        out NativeFileTime kernelTime,
        out NativeFileTime userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(
        ref MemoryStatusEx buffer);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeFileTime
    {
        public uint LowDateTime;
        public uint HighDateTime;

        public readonly ulong ToUInt64()
        {
            return ((ulong)HighDateTime << 32) | LowDateTime;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }
}
