using TestEnvironment.Core.Models;

namespace TestEnvironment.Core.Abstractions;

public interface IMonitoringHistoryStore
{
    Task AppendAsync(
        MonitoringReport report,
        CancellationToken cancellationToken = default);
}
