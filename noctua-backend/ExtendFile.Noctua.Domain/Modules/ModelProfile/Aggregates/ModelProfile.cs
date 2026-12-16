using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.Constants;

namespace ExtendFile.Noctua.Domain.Modules.ModelProfile.Aggregates;

/// <summary>
/// Perfil de modelo reutilizável entre etapas (RN-M01): modelo, esforço, limite de turnos e modelo reserva
/// (RN-M04). O provedor é guardado para permitir outros no futuro (RN-M08). Qual perfil é o padrão da
/// instância fica em <c>InstanceSettings</c>, não aqui.
/// </summary>
public class ModelProfile : AggregateRoot<Guid>
{
    public const int NameMaxLength = 100;
    public const int MaxTurnsMin = 1;
    public const int MaxTurnsMax = 200;
    public const int DefaultMaxTurns = 30;

    public string Name { get; private set; } = string.Empty;
    public string Provider { get; private set; } = ModelProviders.Anthropic;
    public string Model { get; private set; } = string.Empty;
    public ClaudeEffort? Effort { get; private set; }
    public int MaxTurns { get; private set; } = DefaultMaxTurns;
    public string? FallbackModel { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private ModelProfile() { }

    public static ErrorOr<ModelProfile> Create(
        string name,
        string? provider,
        string model,
        ClaudeEffort? effort,
        int? maxTurns,
        string? fallbackModel,
        DateTime nowUtc)
    {
        var profile = new ModelProfile { Id = Guid.NewGuid(), CreatedAtUtc = nowUtc };
        var applied = profile.Apply(name, provider, model, effort, maxTurns, fallbackModel, nowUtc);

        return applied.IsError ? applied.Errors : profile;
    }

    public ErrorOr<Success> Update(
        string name,
        string? provider,
        string model,
        ClaudeEffort? effort,
        int? maxTurns,
        string? fallbackModel,
        DateTime nowUtc)
        => Apply(name, provider, model, effort, maxTurns, fallbackModel, nowUtc);

    private ErrorOr<Success> Apply(
        string name,
        string? provider,
        string model,
        ClaudeEffort? effort,
        int? maxTurns,
        string? fallbackModel,
        DateTime nowUtc)
    {
        var errors = new List<Error>();

        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length is 0 or > NameMaxLength)
            errors.Add(ModelProfileErrors.NameInvalid);

        // Ausente: Anthropic, o único provedor da versão inicial.
        var normalizedProvider = string.IsNullOrWhiteSpace(provider) ? ModelProviders.Anthropic : provider.Trim();
        if (!ModelProviders.IsSupported(normalizedProvider))
            errors.Add(ModelProfileErrors.ProviderNotSupported);

        var trimmedModel = model?.Trim() ?? string.Empty;
        if (!ClaudeModelName.IsValid(trimmedModel))
            errors.Add(ModelProfileErrors.ModelInvalid);

        if (effort is not (null or ClaudeEffort.Low or ClaudeEffort.Medium or ClaudeEffort.High))
            errors.Add(ModelProfileErrors.EffortInvalid);

        var turns = maxTurns ?? DefaultMaxTurns;
        if (turns is < MaxTurnsMin or > MaxTurnsMax)
            errors.Add(ModelProfileErrors.MaxTurnsInvalid);

        var trimmedFallback = string.IsNullOrWhiteSpace(fallbackModel) ? null : fallbackModel.Trim();
        if (trimmedFallback is not null)
        {
            if (!ClaudeModelName.IsValid(trimmedFallback))
                errors.Add(ModelProfileErrors.FallbackModelInvalid);
            else if (string.Equals(trimmedFallback, trimmedModel, StringComparison.OrdinalIgnoreCase))
                errors.Add(ModelProfileErrors.FallbackSameAsModel);
        }

        if (errors.Count > 0)
            return errors;

        Name = trimmedName;
        Provider = ModelProviders.Anthropic;
        Model = trimmedModel;
        Effort = effort;
        MaxTurns = turns;
        FallbackModel = trimmedFallback;
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }
}
