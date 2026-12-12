namespace TestEnvironment.Core.Models;

public sealed record DependencyCheckResult(
    string Name,
    DependencyStatus Status,
    string Executable,
    string Version,
    string Message,
    bool Required);
