using TestEnvironment.Core.Models;
using TestEnvironment.Core.Services;
using Xunit;

namespace TestEnvironment.UnitTests;

public sealed class SystemDiagnosticsTests
{
    private readonly SystemDiagnosticsService _service = new();

    [Fact]
    public void GetHostInformation_ReturnsValidSystemInformation()
    {
        var result = _service.GetHostInformation();

        Assert.False(string.IsNullOrWhiteSpace(result.OperatingSystem));
        Assert.False(string.IsNullOrWhiteSpace(result.Architecture));
        Assert.False(string.IsNullOrWhiteSpace(result.Framework));
        Assert.True(result.LogicalProcessorCount > 0);
    }

    [Fact]
    public void ParseLinuxMemoryInfo_ConvertsKilobytesToBytes()
    {
        const string input = """
            MemTotal:       16384 kB
            MemAvailable:   8192 kB
            MemFree:        4096 kB
            """;

        var result =
            SystemDiagnosticsService.ParseLinuxMemoryInfo(input);

        Assert.Equal(16 * 1024L * 1024, result.TotalBytes);
        Assert.Equal(8 * 1024L * 1024, result.AvailableBytes);
        Assert.Equal(8 * 1024L * 1024, result.UsedBytes);
        Assert.Equal(50.0, result.UsedPercentage);
    }

    [Fact]
    public void ParseLinuxMemoryInfo_HandlesWindowsLineEndings()
    {
        const string input =
            "MemTotal: 16384 kB\r\n" +
            "MemAvailable: 8192 kB\r\n" +
            "MemFree: 4096 kB\r\n";

        var result =
            SystemDiagnosticsService.ParseLinuxMemoryInfo(input);

        Assert.Equal(16 * 1024L * 1024, result.TotalBytes);
        Assert.Equal(8 * 1024L * 1024, result.AvailableBytes);
        Assert.Equal(8 * 1024L * 1024, result.UsedBytes);
        Assert.Equal(50.0, result.UsedPercentage);
    }

    [Fact]
    public void ParseLinuxMemoryInfo_HandlesMissingValues()
    {
        var result =
            SystemDiagnosticsService.ParseLinuxMemoryInfo(
                "MemFree: 1024 kB");

        Assert.Null(result.TotalBytes);
        Assert.Null(result.AvailableBytes);
        Assert.Null(result.UsedPercentage);
    }

    [Fact]
    public void DiskInformation_CalculatesUsedPercentage()
    {
        var disk = new DiskInformation(
            "/",
            "ext4",
            1000,
            250);

        Assert.Equal(750, disk.UsedBytes);
        Assert.Equal(75.0, disk.UsedPercentage);
    }

    [Fact]
    public void MemoryInformation_CalculatesUsedPercentage()
    {
        var memory = new MemoryInformation(
            16000,
            4000,
            "Test");

        Assert.Equal(12000, memory.UsedBytes);
        Assert.Equal(75.0, memory.UsedPercentage);
    }
}
