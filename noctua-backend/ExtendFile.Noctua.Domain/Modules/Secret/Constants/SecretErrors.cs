using ErrorOr;

namespace ExtendFile.Noctua.Domain.Modules.Secret.Constants;

public static class SecretErrors
{
    public static readonly Error NotFound = Error.NotFound(
        "Secret.NotFound", "Segredo não encontrado.");

    public static readonly Error NameInUse = Error.Conflict(
        "Secret.NameInUse", "Já existe um segredo com esse nome.");

    public static readonly Error NameInvalid = Error.Validation(
        "Secret.Name",
        $"O nome do segredo deve começar com uma letra maiúscula e ter só letras maiúsculas, números e _ (até {Aggregates.Secret.NameMaxLength} caracteres). Exemplo: SHEETS_TOKEN.");

    public static readonly Error ValueEmpty = Error.Validation(
        "Secret.Value", "O valor do segredo é obrigatório.");

    public static readonly Error DescriptionInvalid = Error.Validation(
        "Secret.Description",
        $"A descrição deve ter no máximo {Aggregates.Secret.DescriptionMaxLength} caracteres.");

    public static readonly Error NothingToUpdate = Error.Validation(
        "Secret.NothingToUpdate", "Informe o novo valor e/ou a nova descrição.");

    public static Error InUse(IEnumerable<string> automations) => Error.Conflict(
        "Secret.InUse",
        $"O segredo é usado pelas automações ativas: {string.Join(", ", automations)}.");

    /// <summary>Instrução referencia um segredo que não existe: erro de configuração, sem nova tentativa.</summary>
    public static Error ReferenceNotFound(string name) => Error.Validation(
        "Secret.ReferenceNotFound",
        $"A instrução referencia o segredo {name}, que não existe. Cadastre-o ou corrija a referência.");

    /// <summary>O valor guardado não pôde ser decifrado (chaves de proteção diferentes).</summary>
    public static Error Unreadable(string name) => Error.Validation(
        "Secret.Unreadable",
        $"O segredo {name} está ilegível, provavelmente porque as chaves de proteção desta máquina são outras. Cadastre o valor de novo.");
}
