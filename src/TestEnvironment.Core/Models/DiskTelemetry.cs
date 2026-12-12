namespace TestEnvironment.Core.Models;

public sealed record DiskTelemetry(
    string Name,
    string FileSystem,
    long TotalBytes,
    long AvailableBytes,
    double UsedPercentage);
