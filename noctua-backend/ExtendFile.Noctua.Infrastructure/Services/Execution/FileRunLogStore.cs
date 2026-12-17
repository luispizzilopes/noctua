using System.Text;
using System.Text.Json;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Infrastructure.Settings;

namespace ExtendFile.Noctua.Infrastructure.Services.Execution;

/// <summary>
/// JSONL só de acréscimo, um arquivo por execução (<c>logs/&lt;runId&gt;.jsonl</c>). Cada linha é
/// <c>{ts, stepRunId, attempt, type, payload}</c>; o mascaramento de segredos acontece antes de chegar aqui.
/// </summary>
public sealed class FileRunLogStore : IRunLogStore
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping   // log legível: acentos e •••• sem \uXXXX
    };

    private readonly NoctuaPaths _paths;

    public FileRunLogStore(NoctuaPaths paths)
    {
        _paths = paths;
    }

    private string FileOf(Guid runId) => Path.Combine(_paths.Logs, runId.ToString("N") + ".jsonl");

    public async Task AppendAsync(Guid runId, IReadOnlyList<RunLogEntry> entries, CancellationToken cancellationToken = default)
    {
        if (entries.Count == 0)
            return;

        var text = new StringBuilder();
        foreach (var entry in entries)
        {
            using var payload = JsonDocument.Parse(entry.PayloadJson);
            text.AppendLine(JsonSerializer.Serialize(new
            {
                ts = entry.TimestampUtc, stepRunId = entry.StepRunId, attempt = entry.Attempt, type = entry.Type, payload = payload.RootElement
            }, Options));
        }

        await Gate.WaitAsync(cancellationToken);
        try
        {
            Directory.CreateDirectory(_paths.Logs);
            await File.AppendAllTextAsync(FileOf(runId), text.ToString(), new UTF8Encoding(false), cancellationToken);
        }
        finally
        {
            Gate.Release();
        }
    }

    public async Task DeleteAsync(Guid runId, CancellationToken cancellationToken = default)
    {
        await Gate.WaitAsync(cancellationToken);
        try
        {
            var file = FileOf(runId);
            if (File.Exists(file))
                File.Delete(file);
        }
        finally
        {
            Gate.Release();
        }
    }

    public async Task<RunLogPage> ReadAsync(Guid runId, int skip, int take, CancellationToken cancellationToken = default)
    {
        var file = FileOf(runId);
        if (!File.Exists(file))
            return new RunLogPage([], 0);

        string[] lines;
        await Gate.WaitAsync(cancellationToken);
        try
        {
            lines = await File.ReadAllLinesAsync(file, cancellationToken);
        }
        finally
        {
            Gate.Release();
        }

        lines = lines.Where(l => l.Length > 0).ToArray();
        var entries = lines.Skip(skip).Take(take).Select(Parse).ToList();
        return new RunLogPage(entries, lines.Length);
    }

    private static RunLogEntry Parse(string line)
    {
        using var json = JsonDocument.Parse(line);
        var root = json.RootElement;
        return new RunLogEntry(
            root.GetProperty("ts").GetDateTime().ToUniversalTime(),
            root.GetProperty("stepRunId").GetGuid(),
            root.GetProperty("attempt").GetInt32(),
            root.GetProperty("type").GetString()!,
            root.GetProperty("payload").GetRawText());
    }
}
