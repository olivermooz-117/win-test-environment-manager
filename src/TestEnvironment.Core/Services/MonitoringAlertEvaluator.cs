using TestEnvironment.Core.Models;

namespace TestEnvironment.Core.Services;

public sealed class MonitoringAlertEvaluator
{
    public IReadOnlyList<MonitoringAlert> Evaluate(
        TelemetrySample sample,
        MonitoringThresholds thresholds)
    {
        ArgumentNullException.ThrowIfNull(sample);
        ArgumentNullException.ThrowIfNull(thresholds);

        thresholds.Validate();

        var alerts = new List<MonitoringAlert>();

        AddAlert(
            alerts,
            "CPU",
            "System",
            sample.CpuUsagePercentage,
            thresholds.CpuWarning,
            thresholds.CpuCritical);

        AddAlert(
            alerts,
            "Memory",
            "Physical memory",
            sample.MemoryUsagePercentage,
            thresholds.MemoryWarning,
            thresholds.MemoryCritical);

        foreach (var disk in sample.Disks)
        {
            AddAlert(
                alerts,
                "Disk",
                disk.Name,
                disk.UsedPercentage,
                thresholds.DiskWarning,
                thresholds.DiskCritical);
        }

        return alerts;
    }

    private static void AddAlert(
        ICollection<MonitoringAlert> alerts,
        string metric,
        string resource,
        double? value,
        double warningThreshold,
        double criticalThreshold)
    {
        if (!value.HasValue || !double.IsFinite(value.Value))
            return;

        if (value.Value < 0 || value.Value > 100)
            return;

        AlertSeverity? severity = null;
        double threshold = 0;

        if (value.Value >= criticalThreshold)
        {
            severity = AlertSeverity.Critical;
            threshold = criticalThreshold;
        }
        else if (value.Value >= warningThreshold)
        {
            severity = AlertSeverity.Warning;
            threshold = warningThreshold;
        }

        if (!severity.HasValue)
            return;

        var message =
            $"{resource} {metric} utilization is {value.Value:F1}%." +
            $" {severity.Value} threshold: {threshold:F1}%.";

        alerts.Add(new MonitoringAlert(
            metric,
            resource,
            severity.Value,
            value.Value,
            threshold,
            message));
    }
}
