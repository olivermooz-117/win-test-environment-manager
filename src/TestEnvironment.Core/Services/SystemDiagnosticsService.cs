using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using TestEnvironment.Core.Models;

namespace TestEnvironment.Core.Services;

public sealed class SystemDiagnosticsService
{
    private static readonly HashSet<string> SupportedFileSystems =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "ext2", "ext3", "ext4",
            "xfs", "btrfs", "f2fs", "zfs",
            "ntfs", "ntfs3", "refs",
            "exfat", "vfat", "fat", "fat32"
        };

    public HostInformation GetHostInformation()
    {
        return new HostInformation(
            RuntimeInformation.OSDescription,
            RuntimeInformation.OSArchitecture.ToString(),
            RuntimeInformation.FrameworkDescription,
            Environment.ProcessorCount);
    }

    public async Task<CpuUsageInformation?> GetCpuUsageAsync(
        TimeSpan? samplingInterval = null,
        CancellationToken cancellationToken = default)
    {
        var interval = samplingInterval ?? TimeSpan.FromSeconds(1);

        if (interval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(
                nameof(samplingInterval));

        CpuCounters first;

        if (OperatingSystem.IsLinux())
        {
            var initial = ReadLinuxCpuCounters();

            if (initial is null)
                return null;

            first = initial.Value;

            await Task.Delay(interval, cancellationToken);

            var next = ReadLinuxCpuCounters();

            if (next is null)
                return null;

            var usage = CalculateCpuUsage(first, next.Value);

            return usage.HasValue
                ? new CpuUsageInformation(usage.Value, "/proc/stat")
                : null;
        }

        if (OperatingSystem.IsWindows())
        {
            if (!TryGetWindowsCpuCounters(out first))
                return null;

            await Task.Delay(interval, cancellationToken);

            if (!TryGetWindowsCpuCounters(out var next))
                return null;

            var usage = CalculateCpuUsage(first, next);

            return usage.HasValue
                ? new CpuUsageInformation(
                    usage.Value,
                    "Windows GetSystemTimes")
                : null;
        }

        return null;
    }

    public static CpuCounters? ParseLinuxCpuCounters(string content)
    {
        var line = content
            .Split('\n')
            .FirstOrDefault(value =>
                value.StartsWith("cpu ", StringComparison.Ordinal));

        if (line is null)
            return null;

        var parts = line.Split(
            [' ', '\t'],
            StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length < 5)
            return null;

        // Linux reports the first eight CPU counters as:
        // user, nice, system, idle, iowait, irq, softirq, steal.
        // Guest counters are excluded because they overlap user/nice.

        var count = Math.Min(parts.Length - 1, 8);

        ulong total = 0;
        ulong idle = 0;

        for (var i = 1; i <= count; i++)
        {
            if (!ulong.TryParse(parts[i], out var value))
                return null;

            if (ulong.MaxValue - total < value)
                return null;

            total += value;

            // idle and iowait are both treated as idle time.
            if (i == 4 || i == 5)
            {
                if (ulong.MaxValue - idle < value)
                    return null;

                idle += value;
            }
        }

        return new CpuCounters(total, idle);
    }

    public static double? CalculateCpuUsage(
        CpuCounters previous,
        CpuCounters current)
    {
        if (current.Total <= previous.Total ||
            current.Idle < previous.Idle)
        {
            return null;
        }

        var totalDelta = current.Total - previous.Total;
        var idleDelta = current.Idle - previous.Idle;

        if (totalDelta == 0 || idleDelta > totalDelta)
            return null;

        var busyDelta = totalDelta - idleDelta;

        return Math.Clamp(
            (double)busyDelta / totalDelta * 100,
            0,
            100);
    }

    private static CpuCounters? ReadLinuxCpuCounters()
    {
        const string path = "/proc/stat";

        try
        {
            if (!File.Exists(path))
                return null;

            return ParseLinuxCpuCounters(
                File.ReadAllText(path));
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool TryGetWindowsCpuCounters(
        out CpuCounters counters)
    {
        counters = default;

        if (!GetSystemTimes(
            out var idle,
            out var kernel,
            out var user))
        {
            return false;
        }

        // Windows kernel time includes idle time.
        var total = kernel.ToUInt64() + user.ToUInt64();
        var idleValue = idle.ToUInt64();

        if (idleValue > total)
            return false;

        counters = new CpuCounters(total, idleValue);

        return true;
    }

    public MemoryInformation GetMemoryInformation()
    {
        if (OperatingSystem.IsLinux())
        {
            const string memInfoPath = "/proc/meminfo";

            if (!File.Exists(memInfoPath))
            {
                return new MemoryInformation(
                    null,
                    null,
                    "Linux memory information unavailable");
            }

            return ParseLinuxMemoryInfo(
                File.ReadAllText(memInfoPath));
        }

        if (OperatingSystem.IsWindows())
        {
            return GetWindowsMemoryInformation();
        }

        return new MemoryInformation(
            null,
            null,
            "Memory information unsupported on this OS");
    }

    public static MemoryInformation ParseLinuxMemoryInfo(
        string content)
    {
        var values = new Dictionary<string, long>();

        foreach (var line in content.Split('\n'))
        {
            // Split on all whitespace, including Windows CRLF characters.
            var parts = line.Split(
                (char[]?)null,
                StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length < 2)
                continue;

            var key = parts[0].TrimEnd(':');

            if (!long.TryParse(parts[1], out var value))
                continue;

            var multiplier = parts.Length >= 3 &&
                             parts[2] == "kB"
                ? 1024L
                : 1L;

            values[key] = checked(value * multiplier);
        }

        values.TryGetValue("MemTotal", out var total);
        values.TryGetValue("MemAvailable", out var available);

        return new MemoryInformation(
            total > 0 ? total : null,
            available > 0 ? available : null,
            "Linux /proc/meminfo");
    }

    public IReadOnlyList<DiskInformation> GetDiskInformation()
    {
        var disks = new List<DiskInformation>();

        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady)
                    continue;

                var fileSystem = drive.DriveFormat;

                if (!IsSupportedDiskFileSystem(fileSystem))
                    continue;

                var totalBytes = drive.TotalSize;
                var availableBytes = drive.AvailableFreeSpace;

                if (totalBytes <= 0)
                    continue;

                disks.Add(new DiskInformation(
                    drive.Name,
                    fileSystem,
                    totalBytes,
                    availableBytes));
            }
            catch (Exception ex) when (
                ex is IOException or
                UnauthorizedAccessException or
                NotSupportedException)
            {
                // Ignore unavailable or inaccessible drives.
            }
        }

        return disks;
    }

    public static bool IsSupportedDiskFileSystem(string fileSystem)
    {
        return !string.IsNullOrWhiteSpace(fileSystem)
            && SupportedFileSystems.Contains(fileSystem.Trim());
    }

    private static MemoryInformation GetWindowsMemoryInformation()
    {
        var status = new MemoryStatusEx
        {
            Length = (uint)Marshal.SizeOf<MemoryStatusEx>()
        };

        if (!GlobalMemoryStatusEx(ref status))
        {
            return new MemoryInformation(
                null,
                null,
                "Windows memory query failed");
        }

        return new MemoryInformation(
            (long)status.TotalPhysical,
            (long)status.AvailablePhysical,
            "Windows GlobalMemoryStatusEx");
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
