namespace TestEnvironment.Core.Models;

public sealed record ToolRequirement(
    string Name,
    IReadOnlyList<string> ExecutableCandidates,
    IReadOnlyList<string> Arguments,
    string Purpose,
    bool Required);
