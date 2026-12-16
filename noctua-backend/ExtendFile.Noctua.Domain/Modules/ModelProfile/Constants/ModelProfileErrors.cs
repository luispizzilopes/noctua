using ErrorOr;

namespace ExtendFile.Noctua.Domain.Modules.ModelProfile.Constants;

public static class ModelProfileErrors
{
    public static readonly Error NotFound = Error.NotFound(
        "ModelProfile.NotFound", "Perfil de modelo não encontrado.");

    public static readonly Error NameInUse = Error.Conflict(
        "ModelProfile.NameInUse", "Já existe um perfil de modelo com esse nome.");

    public static readonly Error IsDefault = Error.Conflict(
        "ModelProfile.IsDefault",
        "Esse é o perfil padrão da instância. Escolha outro perfil como padrão antes de excluí-lo.");

    public static readonly Error NoDefault = Error.Failure(
        "ModelProfile.NoDefault", "A instância não tem um perfil de modelo padrão.");

    public static readonly Error NameInvalid = Error.Validation(
        "ModelProfile.Name",
        $"O nome é obrigatório e deve ter no máximo {Aggregates.ModelProfile.NameMaxLength} caracteres.");

    public static readonly Error ProviderNotSupported = Error.Validation(
        "ModelProfile.Provider", "Só o provedor Anthropic é suportado nesta versão.");

    public static readonly Error ModelInvalid = Error.Validation(
        "ModelProfile.Model",
        $"O modelo é obrigatório, deve começar com letra ou número e ter no máximo {Claude.ValueObjects.ClaudeModelName.MaxLength} caracteres (letras, números e . _ : / [ ] -).");

    public static readonly Error FallbackModelInvalid = Error.Validation(
        "ModelProfile.FallbackModel",
        $"O modelo reserva deve começar com letra ou número e ter no máximo {Claude.ValueObjects.ClaudeModelName.MaxLength} caracteres (letras, números e . _ : / [ ] -).");

    public static readonly Error FallbackSameAsModel = Error.Validation(
        "ModelProfile.FallbackModel.SameAsModel", "O modelo reserva deve ser diferente do modelo principal.");

    public static readonly Error EffortInvalid = Error.Validation(
        "ModelProfile.Effort", "O nível de esforço deve ser baixo, médio ou alto.");

    public static readonly Error MaxTurnsInvalid = Error.Validation(
        "ModelProfile.MaxTurns",
        $"O limite de turnos por etapa deve estar entre {Aggregates.ModelProfile.MaxTurnsMin} e {Aggregates.ModelProfile.MaxTurnsMax}.");

    public static Error InUse(IEnumerable<string> usages) => Error.Conflict(
        "ModelProfile.InUse",
        $"O perfil é usado por: {string.Join("; ", usages)}.");
}
