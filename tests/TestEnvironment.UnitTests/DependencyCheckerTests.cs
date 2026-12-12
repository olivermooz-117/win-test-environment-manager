using TestEnvironment.Core.Abstractions;
using TestEnvironment.Core.Models;
using TestEnvironment.Core.Services;
using Xunit;

namespace TestEnvironment.UnitTests;

public sealed class DependencyCheckerTests
{
    [Fact]
    public async Task CheckAllAsync_ReportsAvailableDependency()
    {
        var runner = new FakeCommandRunner(
            _ => new CommandResult(0, "10.0.116", ""));

        var checker = new DependencyChecker(
            runner,
            [
                new ToolRequirement(
                    ".NET SDK",
                    ["dotnet"],
                    ["--version"],
                    "Build tools",
                    true)
            ]);

        var results = await checker.CheckAllAsync();

        var result = Assert.Single(results);

        Assert.Equal(DependencyStatus.Available, result.Status);
        Assert.Equal("10.0.116", result.Version);
        Assert.True(result.Required);
    }

    [Fact]
    public async Task CheckAllAsync_ReportsMissingDependency()
    {
        var runner = new FakeCommandRunner(
            _ => new CommandResult(
                -1, "", "Executable not found.", Started: false));

        var checker = new DependencyChecker(
            runner,
            [
                new ToolRequirement(
                    "PowerShell",
                    ["pwsh"],
                    ["--version"],
                    "Automation",
                    true)
            ]);

        var results = await checker.CheckAllAsync();

        var result = Assert.Single(results);

        Assert.Equal(DependencyStatus.Missing, result.Status);
        Assert.True(result.Required);
    }

    [Fact]
    public async Task CheckAllAsync_TriesAlternativeExecutables()
    {
        var runner = new FakeCommandRunner(executable =>
            executable == "python3"
                ? new CommandResult(
                    -1, "", "Not found.", Started: false)
                : new CommandResult(0, "Python 3.13.0", ""));

        var checker = new DependencyChecker(
            runner,
            [
                new ToolRequirement(
                    "Python",
                    ["python3", "python"],
                    ["--version"],
                    "Python runtime",
                    true)
            ]);

        var results = await checker.CheckAllAsync();

        var result = Assert.Single(results);

        Assert.Equal(DependencyStatus.Available, result.Status);
        Assert.Equal("python", result.Executable);
    }

    [Fact]
    public async Task CheckAllAsync_ReportsFailedCommand()
    {
        var runner = new FakeCommandRunner(
            _ => new CommandResult(
                2, "", "Invalid command output."));

        var checker = new DependencyChecker(
            runner,
            [
                new ToolRequirement(
                    "Git",
                    ["git"],
                    ["--version"],
                    "Version control",
                    true)
            ]);

        var results = await checker.CheckAllAsync();

        Assert.Equal(
            DependencyStatus.Failed,
            Assert.Single(results).Status);
    }

    private sealed class FakeCommandRunner(
        Func<string, CommandResult> handler) : ICommandRunner
    {
        public Task<CommandResult> RunAsync(
            string executable,
            IReadOnlyList<string> arguments,
            TimeSpan timeout,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(handler(executable));
        }
    }
}
