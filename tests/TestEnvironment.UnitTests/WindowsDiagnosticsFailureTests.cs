using TestEnvironment.Core.Abstractions;
using TestEnvironment.Core.Models;
using TestEnvironment.Core.Services;
using Xunit;

namespace TestEnvironment.UnitTests;

public sealed class WindowsDiagnosticsFailureTests
{
    [Fact]
    public void GetWindowsMemoryInformation_ReturnsUnavailableWhenProviderFails()
    {
        var provider = new FakeWindowsDiagnosticsProvider
        {
            MemorySucceeds = false
        };

        var service = new SystemDiagnosticsService(provider);

        var result = service.GetWindowsMemoryInformation();

        Assert.Null(result.TotalBytes);
        Assert.Null(result.AvailableBytes);
        Assert.Null(result.UsedPercentage);
        Assert.Equal("Windows memory query failed", result.Source);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1024, -1)]
    [InlineData(1024, 2048)]
    public void GetWindowsMemoryInformation_RejectsInvalidMeasurements(
        long totalBytes,
        long availableBytes)
    {
        var provider = new FakeWindowsDiagnosticsProvider
        {
            TotalMemoryBytes = totalBytes,
            AvailableMemoryBytes = availableBytes
        };

        var service = new SystemDiagnosticsService(provider);

        var result = service.GetWindowsMemoryInformation();

        Assert.Null(result.TotalBytes);
        Assert.Null(result.AvailableBytes);
        Assert.Equal("Windows memory query failed", result.Source);
    }

    [Fact]
    public void GetWindowsMemoryInformation_ReturnsValidMeasurements()
    {
        var provider = new FakeWindowsDiagnosticsProvider
        {
            TotalMemoryBytes = 1024,
            AvailableMemoryBytes = 256
        };

        var service = new SystemDiagnosticsService(provider);

        var result = service.GetWindowsMemoryInformation();

        Assert.Equal(1024, result.TotalBytes);
        Assert.Equal(256, result.AvailableBytes);
        Assert.Equal(768, result.UsedBytes);
        Assert.Equal("Windows GlobalMemoryStatusEx", result.Source);
    }

    [Fact]
    public async Task GetWindowsCpuUsageAsync_ReturnsNullWhenInitialQueryFails()
    {
        var provider = new FakeWindowsDiagnosticsProvider();
        provider.CpuResults.Enqueue((false, default));

        var service = new SystemDiagnosticsService(provider);

        var result = await service.GetWindowsCpuUsageAsync(
            TimeSpan.FromMilliseconds(1));

        Assert.Null(result);
        Assert.Equal(1, provider.CpuCallCount);
    }

    [Fact]
    public async Task GetWindowsCpuUsageAsync_ReturnsNullWhenSecondQueryFails()
    {
        var provider = new FakeWindowsDiagnosticsProvider();

        provider.CpuResults.Enqueue(
            (true, new CpuCounters(1000, 400)));

        provider.CpuResults.Enqueue((false, default));

        var service = new SystemDiagnosticsService(provider);

        var result = await service.GetWindowsCpuUsageAsync(
            TimeSpan.FromMilliseconds(1));

        Assert.Null(result);
        Assert.Equal(2, provider.CpuCallCount);
    }

    [Fact]
    public async Task GetWindowsCpuUsageAsync_RejectsInvalidCounters()
    {
        var provider = new FakeWindowsDiagnosticsProvider();

        provider.CpuResults.Enqueue(
            (true, new CpuCounters(100, 101)));

        var service = new SystemDiagnosticsService(provider);

        var result = await service.GetWindowsCpuUsageAsync(
            TimeSpan.FromMilliseconds(1));

        Assert.Null(result);
    }

    [Fact]
    public async Task GetWindowsCpuUsageAsync_CalculatesValidUsage()
    {
        var provider = new FakeWindowsDiagnosticsProvider();

        provider.CpuResults.Enqueue(
            (true, new CpuCounters(1000, 400)));

        provider.CpuResults.Enqueue(
            (true, new CpuCounters(1200, 500)));

        var service = new SystemDiagnosticsService(provider);

        var result = await service.GetWindowsCpuUsageAsync(
            TimeSpan.FromMilliseconds(1));

        Assert.NotNull(result);
        Assert.Equal(50.0, result.UsagePercentage);
        Assert.Equal("Windows GetSystemTimes", result.Source);
    }

    private sealed class FakeWindowsDiagnosticsProvider
        : IWindowsDiagnosticsProvider
    {
        public Queue<(bool Success, CpuCounters Counters)> CpuResults
            { get; } = new();

        public int CpuCallCount { get; private set; }

        public bool MemorySucceeds { get; set; } = true;

        public long TotalMemoryBytes { get; set; } = 1024;

        public long AvailableMemoryBytes { get; set; } = 256;

        public bool TryGetCpuCounters(out CpuCounters counters)
        {
            CpuCallCount++;

            if (CpuResults.Count == 0)
            {
                counters = default;
                return false;
            }

            var result = CpuResults.Dequeue();
            counters = result.Counters;

            return result.Success;
        }

        public bool TryGetMemoryInformation(
            out long totalBytes,
            out long availableBytes)
        {
            totalBytes = TotalMemoryBytes;
            availableBytes = AvailableMemoryBytes;

            return MemorySucceeds;
        }
    }
}
