using System.Text.Json;
using TestEnvironment.Core.Infrastructure;
using TestEnvironment.Core.Models;
using Xunit;

namespace TestEnvironment.UnitTests;

public sealed class JsonLinesMonitoringHistoryStoreTests
{
    [Fact]
    public async Task AppendAsync_WritesOneJsonRecordPerLine()
    {
        var directory = Path.Combine(
            Path.GetTempPath(),
            "WinTestEnvironmentManagerTests",
            Guid.NewGuid().ToString("N"));

        var path = Path.Combine(directory, "monitoring.jsonl");

        try
        {
            var store = new JsonLinesMonitoringHistoryStore(path);

            await store.AppendAsync(CreateReport());
            await store.AppendAsync(CreateReport());

            var lines = await File.ReadAllLinesAsync(path);

            Assert.Equal(2, lines.Length);

            foreach (var line in lines)
            {
                using var document = JsonDocument.Parse(line);

                Assert.True(
                    document.RootElement.TryGetProperty(
                        "sample",
                        out _));

                Assert.True(
                    document.RootElement.TryGetProperty(
                        "alerts",
                        out _));
            }
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task AppendAsync_RejectsNullReport()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            $"monitoring-{Guid.NewGuid():N}.jsonl");

        var store = new JsonLinesMonitoringHistoryStore(path);

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => store.AppendAsync(null!));
    }

    private static MonitoringReport CreateReport()
    {
        var sample = new TelemetrySample(
            DateTimeOffset.UtcNow,
            35,
            45,
            16_000_000_000,
            8_000_000_000,
            [
                new DiskTelemetry(
                    "/",
                    "ext4",
                    1000,
                    600,
                    40)
            ]);

        return new MonitoringReport(
            sample,
            Array.Empty<MonitoringAlert>());
    }
}
