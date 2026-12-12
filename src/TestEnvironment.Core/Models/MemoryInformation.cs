namespace TestEnvironment.Core.Models;

public sealed record MemoryInformation(
    long? TotalBytes,
    long? AvailableBytes,
    string Source)
{
    public long? UsedBytes =>
        TotalBytes.HasValue && AvailableBytes.HasValue
            ? Math.Max(0, TotalBytes.Value - AvailableBytes.Value)
            : null;

    public double? UsedPercentage =>
        TotalBytes is > 0 && UsedBytes.HasValue
            ? (double)UsedBytes.Value / TotalBytes.Value * 100
            : null;
}
