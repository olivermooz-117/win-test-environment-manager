using System.Globalization;
using TestEnvironment.Core.Infrastructure;
using TestEnvironment.Core.Models;
using TestEnvironment.Core.Services;

var command = args.Length == 0
    ? "inspect"
    : args[0].ToLowerInvariant();

var commandArguments = args.Skip(1).ToArray();

if (command is "help" or "--help" or "-h")
{
    PrintUsage();
    return 0;
}

if (command == "monitor")
{
    return await RunMonitorAsync(commandArguments);
}

if (command != "inspect")
{
    Console.Error.WriteLine($"Unknown command: {command}");
    PrintUsage();
    return 2;
}

return await RunInspectionAsync();

static async Task<int> RunInspectionAsync()
{
    Console.WriteLine("==========================================");
    Console.WriteLine(" Windows Test Environment Manager");
    Console.WriteLine(" System Inspection");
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
            $"[{label}] {result.Name} " +
            $"({(result.Required ? "Required" : "Optional")})");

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
}

static async Task<int> RunMonitorAsync(string[] options)
{
    var intervalSeconds = 5d;
    var historyPath = Path.Combine("data", "monitoring.jsonl");

    for (var index = 0; index < options.Length; index++)
    {
        switch (options[index])
        {
            case "--interval-seconds":
                if (++index >= options.Length ||
                    !double.TryParse(
                        options[index],
                        NumberStyles.Float,
                        CultureInfo.InvariantCulture,
                        out intervalSeconds) ||
                    !double.IsFinite(intervalSeconds) ||
                    intervalSeconds <= 0 ||
                    intervalSeconds > 86400)
                {
                    Console.Error.WriteLine(
                        "Invalid interval. Specify a value greater than 0 " +
                        "and no greater than 86400 seconds.");

                    return 2;
                }

                break;

            case "--history":
                if (++index >= options.Length ||
                    string.IsNullOrWhiteSpace(options[index]))
                {
                    Console.Error.WriteLine(
                        "The --history option requires a file path.");

                    return 2;
                }

                historyPath = options[index];
                break;

            default:
                Console.Error.WriteLine(
                    $"Unknown monitoring option: {options[index]}");

                PrintUsage();
                return 2;
        }
    }

    var fullHistoryPath = Path.GetFullPath(historyPath);

    var thresholds = new MonitoringThresholds();

    var collector = new SystemTelemetryCollector(
        cpuSamplingInterval: TimeSpan.FromSeconds(1));

    var historyStore =
        new JsonLinesMonitoringHistoryStore(fullHistoryPath);

    var service = new ContinuousMonitoringService(
        collector,
        new MonitoringAlertEvaluator(),
        historyStore,
        thresholds);

    using var cancellation = new CancellationTokenSource();

    ConsoleCancelEventHandler cancelHandler = (_, eventArgs) =>
    {
        eventArgs.Cancel = true;
        cancellation.Cancel();
    };

    Console.CancelKeyPress += cancelHandler;

    try
    {
        Console.WriteLine("==========================================");
        Console.WriteLine(" Windows Test Environment Manager");
        Console.WriteLine(" Continuous System Monitoring");
        Console.WriteLine("==========================================");

        Console.WriteLine($"Collection interval: {intervalSeconds:F1} seconds");
        Console.WriteLine($"CPU warning threshold: {thresholds.CpuWarning}%");
        Console.WriteLine($"CPU critical threshold: {thresholds.CpuCritical}%");
        Console.WriteLine($"Memory warning threshold: {thresholds.MemoryWarning}%");
        Console.WriteLine($"Memory critical threshold: {thresholds.MemoryCritical}%");
        Console.WriteLine($"Disk warning threshold: {thresholds.DiskWarning}%");
        Console.WriteLine($"Disk critical threshold: {thresholds.DiskCritical}%");

        Console.WriteLine($"History file: {fullHistoryPath}");
        Console.WriteLine("\nPress Ctrl+C to stop monitoring.\n");

        await service.RunAsync(
            TimeSpan.FromSeconds(intervalSeconds),
            (report, _) =>
            {
                PrintMonitoringReport(report);
                return Task.CompletedTask;
            },
            cancellation.Token);

        return 0;
    }
    catch (OperationCanceledException)
        when (cancellation.IsCancellationRequested)
    {
        Console.WriteLine("\nMonitoring stopped.");
        Console.WriteLine("Historical measurements have been preserved.");

        return 0;
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine(
            $"Monitoring failed: {exception.Message}");

        return 1;
    }
    finally
    {
        Console.CancelKeyPress -= cancelHandler;
    }
}

static void PrintMonitoringReport(MonitoringReport report)
{
    var sample = report.Sample;

    Console.WriteLine(
        $"[{sample.CapturedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm:ss}]");

    Console.WriteLine(
        $"  CPU: {FormatPercentage(sample.CpuUsagePercentage)}");

    Console.WriteLine(
        $"  RAM: {FormatPercentage(sample.MemoryUsagePercentage)}");

    foreach (var disk in sample.Disks)
    {
        Console.WriteLine(
            $"  Disk {disk.Name}: {disk.UsedPercentage:F2}%");
    }

    if (report.Alerts.Count == 0)
    {
        Console.WriteLine("  Status: HEALTHY");
    }
    else
    {
        foreach (var alert in report.Alerts)
        {
            var label = alert.Severity == AlertSeverity.Critical
                ? "CRITICAL"
                : "WARNING";

            Console.WriteLine($"  [{label}] {alert.Message}");
        }
    }

    Console.WriteLine();
}

static string FormatPercentage(double? value)
{
    return value.HasValue
        ? $"{value.Value:F2}%"
        : "Unavailable";
}

static double ToGigabytes(long bytes)
{
    return bytes / 1024d / 1024d / 1024d;
}

static void PrintUsage()
{
    Console.WriteLine(
        """
        Windows Test Environment Manager

        Usage:

          dotnet run --project src/TestEnvironment.Cli
          dotnet run --project src/TestEnvironment.Cli -- inspect

          dotnet run --project src/TestEnvironment.Cli -- monitor

          dotnet run --project src/TestEnvironment.Cli -- monitor \
            --interval-seconds 5 \
            --history data/monitoring.jsonl

          dotnet run --project src/TestEnvironment.Cli -- help

        Commands:

          inspect    Inspect system resources and dependencies.
          monitor    Start continuous system monitoring.
          help       Display this help information.

        Monitoring options:

          --interval-seconds    Delay between monitoring cycles.
          --history              JSON Lines history file location.
        """);
}
