using TestEnvironment.Core.Abstractions;
using TestEnvironment.Core.Models;
using TestEnvironment.Core.Services;
using Xunit;

namespace TestEnvironment.UnitTests;

public sealed class ContinuousMonitoringServiceTests
{
    [Fact]
    public async Task RunAsync_PersistsAndPublishesReport()
    {
        using var cancellation = new CancellationTokenSource();

        var sample = CreateSample(cpu: 95);

        var collector = new FakeCollector(sample);
        var store = new FakeHistoryStore();

        var service = CreateService(collector, store);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.RunAsync(
                TimeSpan.FromHours(1),
                (report, _) =>
                {
                    cancellation.Cancel();
                    return Task.CompletedTask;
                },
                cancellation.Token));

        Assert.Equal(1, collector.CallCount);

        var report = Assert.Single(store.Reports);

        Assert.Equal(sample, report.Sample);
        Assert.Single(report.Alerts);
        Assert.Equal(AlertSeverity.Critical, report.Alerts[0].Severity);
    }

    [Fact]
    public async Task RunAsync_RejectsNonPositiveInterval()
    {
        var collector = new FakeCollector(CreateSample());
        var store = new FakeHistoryStore();
        var service = CreateService(collector, store);

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => service.RunAsync(TimeSpan.Zero));

        Assert.Equal(0, collector.CallCount);
    }

    [Fact]
    public async Task RunAsync_DoesNotCollectWhenAlreadyCancelled()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        var collector = new FakeCollector(CreateSample());
        var store = new FakeHistoryStore();
        var service = CreateService(collector, store);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => service.RunAsync(
                TimeSpan.FromSeconds(1),
                cancellationToken: cancellation.Token));

        Assert.Equal(0, collector.CallCount);
        Assert.Empty(store.Reports);
    }

    private static ContinuousMonitoringService CreateService(
        FakeCollector collector,
        FakeHistoryStore store)
    {
        return new ContinuousMonitoringService(
            collector,
            new MonitoringAlertEvaluator(),
            store,
            new MonitoringThresholds());
    }

    private static TelemetrySample CreateSample(double cpu = 20)
    {
        return new TelemetrySample(
            DateTimeOffset.UtcNow,
            cpu,
            40,
            16_000_000_000,
            8_000_000_000,
            Array.Empty<DiskTelemetry>());
    }

    private sealed class FakeCollector(TelemetrySample sample)
        : ITelemetryCollector
    {
        public int CallCount { get; private set; }

        public Task<TelemetrySample> CollectAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            CallCount++;

            return Task.FromResult(sample);
        }
    }

    private sealed class FakeHistoryStore : IMonitoringHistoryStore
    {
        public List<MonitoringReport> Reports { get; } = [];

        public Task AppendAsync(
            MonitoringReport report,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Reports.Add(report);

            return Task.CompletedTask;
        }
    }
}
