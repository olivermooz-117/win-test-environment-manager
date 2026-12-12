using TestEnvironment.Core.Abstractions;
using TestEnvironment.Core.Models;

namespace TestEnvironment.Core.Services;

public sealed class ContinuousMonitoringService
{
    private readonly ITelemetryCollector _collector;
    private readonly MonitoringAlertEvaluator _alertEvaluator;
    private readonly IMonitoringHistoryStore _historyStore;
    private readonly MonitoringThresholds _thresholds;

    public ContinuousMonitoringService(
        ITelemetryCollector collector,
        MonitoringAlertEvaluator alertEvaluator,
        IMonitoringHistoryStore historyStore,
        MonitoringThresholds thresholds)
    {
        _collector = collector;
        _alertEvaluator = alertEvaluator;
        _historyStore = historyStore;
        _thresholds = thresholds;

        _thresholds.Validate();
    }

    public async Task RunAsync(
        TimeSpan interval,
        Func<MonitoringReport, CancellationToken, Task>? onReport = null,
        CancellationToken cancellationToken = default)
    {
        if (interval <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(
                nameof(interval),
                "Monitoring interval must be greater than zero.");
        }

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var sample = await _collector.CollectAsync(
                cancellationToken);

            var alerts = _alertEvaluator.Evaluate(
                sample,
                _thresholds);

            var report = new MonitoringReport(sample, alerts);

            await _historyStore.AppendAsync(
                report,
                cancellationToken);

            if (onReport is not null)
            {
                await onReport(report, cancellationToken);
            }

            await Task.Delay(interval, cancellationToken);
        }
    }
}
