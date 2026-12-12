namespace TestEnvironment.Core.Models;

public sealed record CommandResult(
    int ExitCode,
    string StandardOutput,
    string StandardError,
    bool Started = true,
    bool TimedOut = false)
{
    public bool Succeeded => Started && !TimedOut && ExitCode == 0;
}
