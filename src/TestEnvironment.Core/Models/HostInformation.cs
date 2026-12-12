namespace TestEnvironment.Core.Models;

public sealed record HostInformation(
    string OperatingSystem,
    string Architecture,
    string Framework,
    int LogicalProcessorCount);
