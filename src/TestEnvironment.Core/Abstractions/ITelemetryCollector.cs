using TestEnvironment.Core.Models;

namespace TestEnvironment.Core.Abstractions;

public interface ITelemetryCollector
{
    Task<TelemetrySample> CollectAsync(
        CancellationToken cancellationToken = default);
}
