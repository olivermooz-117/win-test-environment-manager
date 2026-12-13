using System.IO;
using System.Runtime.InteropServices;
using TestEnvironment.Core.Abstractions;
using TestEnvironment.Core.Infrastructure;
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

    private readonly IWindowsDiagnosticsProvider
        _windowsDiagnosticsProvider;

    public SystemDiagnosticsService(
        IWindowsDiagnosticsProvider? windowsDiagnosticsProvider = null)
    {
        _windowsDiagnosticsProvider =
            windowsDiagnosticsProvider ?? new WindowsDiagnosticsProvider();
    }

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
            return await GetWindowsCpuUsageAsync(
                interval,
                cancellationToken);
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

    internal async Task<CpuUsageInformation?> GetWindowsCpuUsageAsync(
        TimeSpan samplingInterval,
        CancellationToken cancellationToken = default)
    {
        if (!TryGetWindowsCpuCounters(out var first))
            return null;

        await Task.Delay(samplingInterval, cancellationToken);

        if (!TryGetWindowsCpuCounters(out var next))
            return null;

        var usage = CalculateCpuUsage(first, next);

        return usage.HasValue
            ? new CpuUsageInformation(
                usage.Value,
                "Windows GetSystemTimes")
            : null;
    }

    private bool TryGetWindowsCpuCounters(
        out CpuCounters counters)
    {
        counters = default;

        if (!_windowsDiagnosticsProvider.TryGetCpuCounters(
                out var result))
        {
            return false;
        }

        if (result.Total == 0 || result.Idle > result.Total)
            return false;

        counters = result;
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

    internal MemoryInformation GetWindowsMemoryInformation()
    {
        if (!_windowsDiagnosticsProvider.TryGetMemoryInformation(
                out var totalBytes,
                out var availableBytes) ||
            totalBytes <= 0 ||
            availableBytes < 0 ||
            availableBytes > totalBytes)
        {
            return new MemoryInformation(
                null,
                null,
                "Windows memory query failed");
        }

        return new MemoryInformation(
            totalBytes,
            availableBytes,
            "Windows GlobalMemoryStatusEx");
    }
}
