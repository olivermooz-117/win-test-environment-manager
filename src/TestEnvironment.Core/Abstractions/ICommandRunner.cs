using TestEnvironment.Core.Models;

namespace TestEnvironment.Core.Abstractions;

public interface ICommandRunner
{
    Task<CommandResult> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken = default);
}
