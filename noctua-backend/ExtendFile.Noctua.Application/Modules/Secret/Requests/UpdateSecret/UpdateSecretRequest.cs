namespace ExtendFile.Noctua.Application.Modules.Secret.Requests.UpdateSecret;

/// <param name="Value">Novo valor; ausente mantém o atual.</param>
/// <param name="Description">Nova descrição; ausente mantém a atual e vazia apaga.</param>
public record UpdateSecretRequest(string? Value, string? Description);
