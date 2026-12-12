namespace TestEnvironment.Core.Models;

public sealed record TelemetrySample(
    DateTimeOffset CapturedAtUtc,
    double? CpuUsagePercentage,
    double? MemoryUsagePercentage,
    long? TotalMemoryBytes,
    long? AvailableMemoryBytes,
    IReadOnlyList<DiskTelemetry> Disks);
