namespace TestEnvironment.Core.Models;

public readonly record struct CpuCounters(
    ulong Total,
    ulong Idle);
