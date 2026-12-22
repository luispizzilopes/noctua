using ExtendFile.Noctua.Domain.Common;
using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Settings.Constants;
using ExtendFile.Noctua.Domain.Modules.Settings.Events;
using ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Settings.Aggregates;

/// <summary>Configurações globais da instância. Existe uma única linha (singleton).</summary>
public class InstanceSettings : AggregateRoot<Guid>
{
    public static readonly Guid SingletonId = new("00000000-0000-0000-0000-000000000001");

    public string TimeZoneId { get; private set; } = SettingsDefaults.TimeZoneId;
    public Limits Limits { get; private set; } = Limits.Default;
    public Retention Retention { get; private set; } = Retention.Default;
    public QuietHours QuietHours { get; private set; } = QuietHours.Default;
    public DailyDigest DailyDigest { get; private set; } = DailyDigest.Default;

    /// <summary>
    /// Quando a configuração inicial foi concluída pela última vez. Além de informativo, é
    /// alterado a cada configuração inicial, o que faz duas configurações simultâneas
    /// colidirem na versão do agregado: só uma delas gera o token.
    /// </summary>
    public DateTime? SetupCompletedAtUtc { get; private set; }

    /// <summary>
    /// Perfil de modelo padrão da instância (RN-M02). Guardado aqui, e não como marca no perfil, para haver
    /// sempre um só. Nulo apenas antes da configuração inicial semear os perfis.
    /// </summary>
    public Guid? DefaultModelProfileId { get; private set; }

    /// <summary>Nome que vai como autor nos arquivos exportados (RN-A16). Opcional.</summary>
    public string? AuthorName { get; private set; }

    /// <summary>Alertas nativos do sistema operacional da máquina quando nenhuma tela está aberta (RN-N11). Desligado por padrão.</summary>
    public bool OsAlertsEnabled { get; private set; }

    /// <summary>Allowlist de destinos das etapas HTTP (RN-H11): "host" ou "host:porta", já normalizados. Só quem tem o token local altera.</summary>
    public IReadOnlyList<string> HttpHostAllowlist { get; private set; } = [];

    /// <summary>URL pública base e limites do callback das etapas HTTP (RN-H36, RN-H37).</summary>
    public CallbackSettings Callback { get; private set; } = CallbackSettings.Default;

    private InstanceSettings() : base(SingletonId) { }

    public static InstanceSettings CreateDefault() => new();

    public static bool IsValidTimeZone(string? timeZoneId)
    {
        if (string.IsNullOrWhiteSpace(timeZoneId))
            return false;

        return TimeZoneResolver.TryFind(timeZoneId, out _);
    }

    public ErrorOr<Success> Update(
        string timeZoneId,
        Limits limits,
        Retention retention,
        QuietHours quietHours,
        DailyDigest dailyDigest,
        string? authorName = null,
        bool osAlertsEnabled = false)
    {
        if (!IsValidTimeZone(timeZoneId))
            return SettingsErrors.InvalidTimeZone;

        var author = string.IsNullOrWhiteSpace(authorName) ? null : authorName.Trim();
        if (author is { Length: > SettingsRanges.AuthorNameMaxLength })
            return SettingsErrors.AuthorName;

        TimeZoneId = timeZoneId.Trim();
        Limits = limits;
        Retention = retention;
        QuietHours = quietHours;
        DailyDigest = dailyDigest;
        AuthorName = author;
        OsAlertsEnabled = osAlertsEnabled;

        AddEvent(new InstanceSettingsUpdated());
        return Result.Success;
    }

    /// <summary>
    /// Registra a configuração inicial. O fuso do sistema operacional só é adotado na primeira
    /// vez: ao refazer a configuração depois de redefinir o token, o fuso escolhido é mantido.
    /// </summary>
    public void CompleteSetup(string operatingSystemTimeZoneId, DateTime nowUtc)
    {
        if (SetupCompletedAtUtc is null && IsValidTimeZone(operatingSystemTimeZoneId))
            TimeZoneId = operatingSystemTimeZoneId;

        SetupCompletedAtUtc = nowUtc;
        AddEvent(new InstanceSettingsUpdated());
    }

    /// <summary>A existência do perfil é conferida por quem chama (caso de uso).</summary>
    public void SetDefaultModelProfile(Guid modelProfileId)
    {
        DefaultModelProfileId = modelProfileId;
        AddEvent(new InstanceSettingsUpdated());
    }

    public const int MaxHttpHosts = 100;

    /// <summary>Substitui a allowlist. Só host (e porta opcional) é aceito: nada de esquema, caminho ou curinga (RN-H11).</summary>
    public ErrorOr<Success> SetHttpHostAllowlist(IEnumerable<string>? hosts)
    {
        var entries = new List<string>();
        var errors = new List<Error>();
        foreach (var raw in hosts ?? [])
        {
            var (entry, error) = ExtendFile.Noctua.Domain.Modules.Automation.Services.DestinationRules.ParseAllowedHost(raw);
            if (entry is null)
                errors.Add(Error.Validation("httpHosts", $"\"{raw}\": {error}"));
            else if (!entries.Contains(entry.ToString()))
                entries.Add(entry.ToString());
        }

        if (entries.Count > MaxHttpHosts)
            errors.Add(Error.Validation("httpHosts", $"Use no máximo {MaxHttpHosts} hosts."));

        if (errors.Count > 0)
            return errors;

        HttpHostAllowlist = entries;
        AddEvent(new InstanceSettingsUpdated());
        return Result.Success;
    }

    public ErrorOr<Success> SetCallbackSettings(CallbackSettings callback)
    {
        Callback = callback;
        AddEvent(new InstanceSettingsUpdated());
        return Result.Success;
    }

    public InstanceSettingsSnapshot ToSnapshot()
        => new(TimeZoneId, Limits, Retention, QuietHours, DailyDigest, DefaultModelProfileId, AuthorName, OsAlertsEnabled, HttpHostAllowlist, Callback);
}
