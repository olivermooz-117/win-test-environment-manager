using TestEnvironment.Core.Models;
using TestEnvironment.Core.Services;
using Xunit;

namespace TestEnvironment.UnitTests;

public sealed class CpuMonitoringTests
{
    [Fact]
    public void ParseLinuxCpuCounters_ParsesValidInput()
    {
        const string input = """
            cpu  100 20 30 400 10 5 5 0 15 2
            cpu0 50 10 15 200 5 2 2 0
            """;

        var result =
            SystemDiagnosticsService.ParseLinuxCpuCounters(input);

        Assert.NotNull(result);
        Assert.Equal(570UL, result.Value.Total);
        Assert.Equal(410UL, result.Value.Idle);
    }

    [Fact]
    public void ParseLinuxCpuCounters_ReturnsNullForMissingCpuLine()
    {
        var result =
            SystemDiagnosticsService.ParseLinuxCpuCounters(
                "cpu0 100 20 30 400");

        Assert.Null(result);
    }

    [Fact]
    public void ParseLinuxCpuCounters_ReturnsNullForInvalidCounters()
    {
        var result =
            SystemDiagnosticsService.ParseLinuxCpuCounters(
                "cpu 100 20 invalid 400");

        Assert.Null(result);
    }

    [Fact]
    public void CalculateCpuUsage_ReturnsCorrectPercentage()
    {
        var previous = new CpuCounters(1000, 400);
        var current = new CpuCounters(1200, 500);

        var result =
            SystemDiagnosticsService.CalculateCpuUsage(
                previous,
                current);

        Assert.Equal(50.0, result);
    }

    [Fact]
    public void CalculateCpuUsage_ReturnsNullWhenCountersDoNotAdvance()
    {
        var counters = new CpuCounters(1000, 400);

        var result =
            SystemDiagnosticsService.CalculateCpuUsage(
                counters,
                counters);

        Assert.Null(result);
    }

    [Fact]
    public void CalculateCpuUsage_ReturnsNullWhenIdleCounterDecreases()
    {
        var previous = new CpuCounters(1000, 500);
        var current = new CpuCounters(1200, 450);

        var result =
            SystemDiagnosticsService.CalculateCpuUsage(
                previous,
                current);

        Assert.Null(result);
    }
}
