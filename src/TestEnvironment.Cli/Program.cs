using TestEnvironment.Core.Infrastructure;
using TestEnvironment.Core.Models;
using TestEnvironment.Core.Services;

Console.WriteLine("==========================================");
Console.WriteLine(" Windows Test Environment Manager");
Console.WriteLine("==========================================");

var diagnostics = new SystemDiagnosticsService();

var host = diagnostics.GetHostInformation();
var cpu = await diagnostics.GetCpuUsageAsync();
var memory = diagnostics.GetMemoryInformation();
var disks = diagnostics.GetDiskInformation();

Console.WriteLine("\n========== HOST INFORMATION ==========");
Console.WriteLine($"OS: {host.OperatingSystem}");
Console.WriteLine($"Architecture: {host.Architecture}");
Console.WriteLine($"Framework: {host.Framework}");
Console.WriteLine($"Logical processors: {host.LogicalProcessorCount}");

Console.WriteLine("\n========== CPU INFORMATION ==========");

if (cpu is not null)
{
    Console.WriteLine(
        $"CPU utilization: {cpu.UsagePercentage:F2}%");

    Console.WriteLine($"Source: {cpu.Source}");
}
else
{
    Console.WriteLine("CPU utilization unavailable.");
}

Console.WriteLine("\n========== MEMORY INFORMATION ==========");

if (memory.TotalBytes.HasValue &&
    memory.AvailableBytes.HasValue &&
    memory.UsedBytes.HasValue)
{
    Console.WriteLine(
        $"Total RAM: {ToGigabytes(memory.TotalBytes.Value):F2} GB");

    Console.WriteLine(
        $"Used RAM: {ToGigabytes(memory.UsedBytes.Value):F2} GB");

    Console.WriteLine(
        $"Available RAM: {ToGigabytes(memory.AvailableBytes.Value):F2} GB");

    Console.WriteLine(
        $"RAM utilization: {memory.UsedPercentage:F2}%");
}
else
{
    Console.WriteLine(memory.Source);
}

Console.WriteLine($"Source: {memory.Source}");

Console.WriteLine("\n========== DISK INFORMATION ==========");

foreach (var disk in disks)
{
    Console.WriteLine($"\nDrive: {disk.Name}");
    Console.WriteLine($"Filesystem: {disk.FileSystem}");
    Console.WriteLine($"Total: {ToGigabytes(disk.TotalBytes):F2} GB");
    Console.WriteLine($"Used: {ToGigabytes(disk.UsedBytes):F2} GB");
    Console.WriteLine($"Available: {ToGigabytes(disk.AvailableBytes):F2} GB");
    Console.WriteLine($"Utilization: {disk.UsedPercentage:F2}%");
}

Console.WriteLine("\n========== DEPENDENCY INSPECTION ==========");

var checker = new DependencyChecker(new ProcessCommandRunner());
var results = await checker.CheckAllAsync();

foreach (var result in results)
{
    var label = result.Status switch
    {
        DependencyStatus.Available => "OK",
        DependencyStatus.Missing => "MISSING",
        DependencyStatus.Failed => "FAILED",
        DependencyStatus.TimedOut => "TIMEOUT",
        _ => "UNKNOWN"
    };

    Console.WriteLine(
        $"[{label}] {result.Name} ({(result.Required ? "Required" : "Optional")})");

    Console.WriteLine($"  Executable: {result.Executable}");

    if (!string.IsNullOrWhiteSpace(result.Version))
        Console.WriteLine($"  Version: {result.Version}");

    Console.WriteLine($"  Details: {result.Message}");
}

var requiredIssues = results.Count(
    result => result.Required &&
              result.Status != DependencyStatus.Available);

Console.WriteLine("\n==========================================");
Console.WriteLine($"Dependencies checked: {results.Count}");
Console.WriteLine($"Required dependency issues: {requiredIssues}");
Console.WriteLine("==========================================");

return requiredIssues == 0 ? 0 : 1;

static double ToGigabytes(long bytes) =>
    bytes / 1024d / 1024d / 1024d;
