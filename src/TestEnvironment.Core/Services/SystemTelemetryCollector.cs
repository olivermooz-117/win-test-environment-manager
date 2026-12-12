using TestEnvironment.Core.Abstractions;
using TestEnvironment.Core.Models;

namespace TestEnvironment.Core.Services;

public sealed class SystemTelemetryCollector : ITelemetryCollector
{
    private readonly SystemDiagnosticsService _diagnostics;
    private readonly TimeSpan _cpuSamplingInterval;

    public SystemTelemetryCollector(
        SystemDiagnosticsService? diagnostics = null,
        TimeSpan? cpuSamplingInterval = null)
    {
        _diagnostics = diagnostics ?? new SystemDiagnosticsService();

        _cpuSamplingInterval =
            cpuSamplingInterval ?? TimeSpan.FromSeconds(1);

        if (_cpuSamplingInterval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cpuSamplingInterval));
        }
    }

    public async Task<TelemetrySample> CollectAsync(
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var cpu = await _diagnostics.GetCpuUsageAsync(
            _cpuSamplingInterval,
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();

        var memory = _diagnostics.GetMemoryInformation();
        var disks = _diagnostics.GetDiskInformation()
            .Select(disk => new DiskTelemetry(
                disk.Name,
                disk.FileSystem,
                disk.TotalBytes,
                disk.AvailableBytes,
                disk.UsedPercentage))
            .ToArray();

        return new TelemetrySample(
            DateTimeOffset.UtcNow,
            cpu?.UsagePercentage,
            memory.UsedPercentage,
            memory.TotalBytes,
            memory.AvailableBytes,
            disks);
    }
}
