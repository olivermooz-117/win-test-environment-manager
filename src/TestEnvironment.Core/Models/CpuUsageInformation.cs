namespace TestEnvironment.Core.Models;

public sealed record CpuUsageInformation(
    double UsagePercentage,
    string Source);
