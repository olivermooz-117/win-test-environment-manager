using TestEnvironment.Core.Services;
using Xunit;

namespace TestEnvironment.UnitTests;

public sealed class SystemTelemetryCollectorTests
{
    [Fact]
    public async Task CollectAsync_ReturnsValidSystemMeasurements()
    {
        var collector = new SystemTelemetryCollector(
            cpuSamplingInterval: TimeSpan.FromMilliseconds(50));

        var sample = await collector.CollectAsync();

        Assert.True(sample.CapturedAtUtc.Offset == TimeSpan.Zero);

        if (sample.CpuUsagePercentage.HasValue)
        {
            Assert.InRange(
                sample.CpuUsagePercentage.Value,
                0,
                100);
        }

        if (sample.MemoryUsagePercentage.HasValue)
        {
            Assert.InRange(
                sample.MemoryUsagePercentage.Value,
                0,
                100);
        }

        Assert.NotNull(sample.Disks);

        foreach (var disk in sample.Disks)
        {
            Assert.InRange(disk.UsedPercentage, 0, 100);
            Assert.True(disk.TotalBytes > 0);
            Assert.True(disk.AvailableBytes >= 0);
        }
    }
}
