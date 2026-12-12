namespace TestEnvironment.Core.Models;

public sealed record MonitoringThresholds
{
    public double CpuWarning { get; init; } = 70;
    public double CpuCritical { get; init; } = 90;

    public double MemoryWarning { get; init; } = 80;
    public double MemoryCritical { get; init; } = 90;

    public double DiskWarning { get; init; } = 80;
    public double DiskCritical { get; init; } = 90;

    public void Validate()
    {
        ValidatePair("CPU", CpuWarning, CpuCritical);
        ValidatePair("Memory", MemoryWarning, MemoryCritical);
        ValidatePair("Disk", DiskWarning, DiskCritical);
    }

    private static void ValidatePair(
        string name,
        double warning,
        double critical)
    {
        if (!double.IsFinite(warning) ||
            !double.IsFinite(critical) ||
            warning < 0 ||
            critical > 100 ||
            warning >= critical)
        {
            throw new ArgumentOutOfRangeException(
                name,
                $"{name} thresholds must be finite, between 0 and 100, " +
                "with warning strictly below critical.");
        }
    }
}
