namespace TestEnvironment.Core.Models;

public sealed record MonitoringReport(
    TelemetrySample Sample,
    IReadOnlyList<MonitoringAlert> Alerts);
