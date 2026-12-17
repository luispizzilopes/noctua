using System.Text.Json;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Settings;

namespace ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;

/// <summary>
/// Guarda o último estado dos limites do plano na memória e em <c>claude-usage.json</c> (na pasta de dados do Noctua), para
/// sobreviver a reinícios. Só contém percentuais e horários de reinício; nada de credenciais ou de dados da conta.
/// </summary>
public sealed class ClaudeUsageStore : IClaudeUsageStore
{
    public const string FileName = "claude-usage.json";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly string _file;
    private readonly IClock _clock;
    private readonly object _gate = new();
    private ClaudeUsageSnapshot? _latest;

    public ClaudeUsageStore(NoctuaPaths paths, IClock clock)
    {
        _file = Path.Combine(paths.Root, FileName);
        _clock = clock;
        _latest = Load();
    }

    public ClaudeUsageSnapshot? Latest
    {
        get
        {
            lock (_gate)
                return _latest;
        }
    }

    public void Record(ClaudeRateLimit limit)
    {
        lock (_gate)
        {
            var fiveHour = limit.Windows.FirstOrDefault(w => w.Kind == "five_hour") ?? _latest?.FiveHour;
            var sevenDay = limit.Windows.FirstOrDefault(w => w.Kind == "seven_day") ?? _latest?.SevenDay;
            _latest = new ClaudeUsageSnapshot(fiveHour, sevenDay, _clock.UtcNow);
            Save(_latest);
        }
    }

    private ClaudeUsageSnapshot? Load()
    {
        try
        {
            return File.Exists(_file) ? JsonSerializer.Deserialize<ClaudeUsageSnapshot>(File.ReadAllText(_file), Json) : null;
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            return null; // arquivo ilegível: recomeça no próximo evento
        }
    }

    private void Save(ClaudeUsageSnapshot snapshot)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, JsonSerializer.Serialize(snapshot, Json));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // não persistir não impede o uso: o valor continua na memória
        }
    }
}
