using TestEnvironment.Core.Abstractions;
using TestEnvironment.Core.Models;

namespace TestEnvironment.Core.Services;

public sealed class DependencyChecker
{
    private readonly ICommandRunner _commandRunner;
    private readonly IReadOnlyList<ToolRequirement> _requirements;

    public DependencyChecker(
        ICommandRunner commandRunner,
        IReadOnlyList<ToolRequirement>? requirements = null)
    {
        _commandRunner = commandRunner;
        _requirements = requirements ?? CreateDefaultRequirements();
    }

    public async Task<IReadOnlyList<DependencyCheckResult>> CheckAllAsync(
        CancellationToken cancellationToken = default)
    {
        var results = new List<DependencyCheckResult>();

        foreach (var requirement in _requirements)
        {
            cancellationToken.ThrowIfCancellationRequested();

            CommandResult? lastStartedResult = null;
            string? selectedExecutable = null;
            string? version = null;

            foreach (var executable in requirement.ExecutableCandidates)
            {
                var result = await _commandRunner.RunAsync(
                    executable,
                    requirement.Arguments,
                    TimeSpan.FromSeconds(5),
                    cancellationToken);

                if (result.Succeeded)
                {
                    selectedExecutable = executable;

                    version = string.Join(
                        Environment.NewLine,
                        new[] { result.StandardOutput, result.StandardError }
                            .Where(value => !string.IsNullOrWhiteSpace(value)))
                        .Trim();

                    break;
                }

                if (result.Started)
                {
                    lastStartedResult = result;
                    selectedExecutable = executable;
                }
            }

            if (selectedExecutable is not null &&
                version is not null)
            {
                results.Add(new DependencyCheckResult(
                    requirement.Name,
                    DependencyStatus.Available,
                    selectedExecutable,
                    version,
                    "Dependency detected successfully.",
                    requirement.Required));

                continue;
            }

            var status = lastStartedResult is null
                ? DependencyStatus.Missing
                : lastStartedResult.TimedOut
                    ? DependencyStatus.TimedOut
                    : DependencyStatus.Failed;

            var message = status switch
            {
                DependencyStatus.Missing =>
                    "None of the executable candidates were found.",

                DependencyStatus.TimedOut =>
                    "The dependency check exceeded its time limit.",

                _ =>
                    $"Command exited with code {lastStartedResult!.ExitCode}: " +
                    (string.IsNullOrWhiteSpace(lastStartedResult.StandardError)
                        ? lastStartedResult.StandardOutput
                        : lastStartedResult.StandardError).Trim()
            };

            results.Add(new DependencyCheckResult(
                requirement.Name,
                status,
                selectedExecutable ?? string.Join(", ", requirement.ExecutableCandidates),
                "",
                message,
                requirement.Required));
        }

        return results;
    }

    private static IReadOnlyList<ToolRequirement> CreateDefaultRequirements()
    {
        IReadOnlyList<string> pythonCandidates = OperatingSystem.IsWindows()
            ? ["py", "python", "python3"]
            : ["python3", "python"];

        return
        [
            new(
                ".NET SDK",
                ["dotnet"],
                ["--version"],
                "Build and application runtime",
                true),

            new(
                "Git",
                ["git"],
                ["--version"],
                "Version control",
                true),

            new(
                "Python",
                pythonCandidates,
                ["--version"],
                "Python test execution",
                true),

            new(
                "pytest",
                ["pytest"],
                ["--version"],
                "Automated Python testing",
                true),

            new(
                "PowerShell",
                ["pwsh"],
                ["--version"],
                "Environment automation",
                true),

            new(
                "Docker",
                ["docker"],
                ["--version"],
                "Containerized test environments",
                false)
        ];
    }
}
