namespace TestEnvironment.Core.Models;

public sealed record DiskInformation(
    string Name,
    string FileSystem,
    long TotalBytes,
    long AvailableBytes)
{
    public long UsedBytes =>
        Math.Max(0, TotalBytes - AvailableBytes);

    public double UsedPercentage =>
        TotalBytes > 0
            ? (double)UsedBytes / TotalBytes * 100
            : 0;
}
