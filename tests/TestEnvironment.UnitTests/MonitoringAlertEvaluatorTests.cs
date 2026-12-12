using TestEnvironment.Core.Models;
using TestEnvironment.Core.Services;
using Xunit;

namespace TestEnvironment.UnitTests;

public sealed class MonitoringAlertEvaluatorTests
{
    private readonly MonitoringAlertEvaluator _evaluator = new();

    private static MonitoringThresholds Thresholds => new();

    [Fact]
    public void Evaluate_ReturnsWarning_WhenCpuCrossesWarningThreshold()
    {
        var sample = CreateSample(cpu: 75);

        var alerts = _evaluator.Evaluate(sample, Thresholds);

        var alert = Assert.Single(alerts);

        Assert.Equal("CPU", alert.Metric);
        Assert.Equal(AlertSeverity.Warning, alert.Severity);
        Assert.Equal(70, alert.Threshold);
    }

    [Fact]
    public void Evaluate_ReturnsCritical_WhenCpuCrossesCriticalThreshold()
    {
        var sample = CreateSample(cpu: 95);

        var alerts = _evaluator.Evaluate(sample, Thresholds);

        var alert = Assert.Single(alerts);

        Assert.Equal(AlertSeverity.Critical, alert.Severity);
        Assert.Equal(90, alert.Threshold);
    }

    [Fact]
    public void Evaluate_ReturnsMemoryWarning_WhenThresholdIsReached()
    {
        var sample = CreateSample(memory: 80);

        var alerts = _evaluator.Evaluate(sample, Thresholds);

        var alert = Assert.Single(alerts);

        Assert.Equal("Memory", alert.Metric);
        Assert.Equal(AlertSeverity.Warning, alert.Severity);
    }

    [Fact]
    public void Evaluate_ReturnsDiskCritical_WhenDiskIsNearlyFull()
    {
        var sample = CreateSample(
            disks:
            [
                new DiskTelemetry(
                    "/",
                    "ext4",
                    1000,
                    50,
                    95)
            ]);

        var alerts = _evaluator.Evaluate(sample, Thresholds);

        var alert = Assert.Single(alerts);

        Assert.Equal("Disk", alert.Metric);
        Assert.Equal("/", alert.Resource);
        Assert.Equal(AlertSeverity.Critical, alert.Severity);
    }

    [Fact]
    public void Evaluate_ReturnsNoAlerts_WhenAllMetricsAreHealthy()
    {
        var sample = CreateSample(
            cpu: 20,
            memory: 40,
            disks:
            [
                new DiskTelemetry(
                    "/",
                    "ext4",
                    1000,
                    800,
                    20)
            ]);

        var alerts = _evaluator.Evaluate(sample, Thresholds);

        Assert.Empty(alerts);
    }

    [Fact]
    public void Evaluate_IgnoresUnavailableMeasurements()
    {
        var sample = CreateSample(
            cpu: null,
            memory: null);

        var alerts = _evaluator.Evaluate(sample, Thresholds);

        Assert.Empty(alerts);
    }

    [Fact]
    public void Evaluate_RejectsInvalidThresholdConfiguration()
    {
        var sample = CreateSample();

        var invalidThresholds = new MonitoringThresholds
        {
            CpuWarning = 90,
            CpuCritical = 80
        };

        Assert.Throws<ArgumentOutOfRangeException>(
            () => _evaluator.Evaluate(sample, invalidThresholds));
    }

    private static TelemetrySample CreateSample(
        double? cpu = 20,
        double? memory = 40,
        IReadOnlyList<DiskTelemetry>? disks = null)
    {
        return new TelemetrySample(
            DateTimeOffset.UtcNow,
            cpu,
            memory,
            16_000_000_000,
            8_000_000_000,
            disks ?? Array.Empty<DiskTelemetry>());
    }
}
