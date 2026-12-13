using TestEnvironment.Core.Models;

namespace TestEnvironment.Core.Abstractions;

public interface IWindowsDiagnosticsProvider
{
    bool TryGetCpuCounters(out CpuCounters counters);

    bool TryGetMemoryInformation(
        out long totalBytes,
        out long availableBytes);
}
