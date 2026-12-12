using System.Text;
using System.Text.Json;
using TestEnvironment.Core.Abstractions;
using TestEnvironment.Core.Models;

namespace TestEnvironment.Core.Infrastructure;

public sealed class JsonLinesMonitoringHistoryStore
    : IMonitoringHistoryStore
{
    private static readonly JsonSerializerOptions JsonOptions =
        new(JsonSerializerDefaults.Web);

    private readonly string _filePath;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public JsonLinesMonitoringHistoryStore(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            throw new ArgumentException(
                "A history file path is required.",
                nameof(filePath));
        }

        _filePath = Path.GetFullPath(filePath);
    }

    public async Task AppendAsync(
        MonitoringReport report,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(report);

        await _writeLock.WaitAsync(cancellationToken);

        try
        {
            var directory = Path.GetDirectoryName(_filePath);

            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var json = JsonSerializer.Serialize(report, JsonOptions);

            await using var stream = new FileStream(
                _filePath,
                FileMode.Append,
                FileAccess.Write,
                FileShare.Read,
                bufferSize: 4096,
                options: FileOptions.Asynchronous);

            await using var writer = new StreamWriter(
                stream,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
                bufferSize: 1024,
                leaveOpen: true);

            await writer.WriteLineAsync(
                json.AsMemory(),
                cancellationToken);

            await writer.FlushAsync(cancellationToken);
        }
        finally
        {
            _writeLock.Release();
        }
    }
}
