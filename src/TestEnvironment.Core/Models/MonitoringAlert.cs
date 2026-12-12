namespace TestEnvironment.Core.Models;

public sealed record MonitoringAlert(
    string Metric,
    string Resource,
    AlertSeverity Severity,
    double CurrentValue,
    double Threshold,
    string Message);
