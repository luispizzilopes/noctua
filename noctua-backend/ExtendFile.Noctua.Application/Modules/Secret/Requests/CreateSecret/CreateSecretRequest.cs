namespace ExtendFile.Noctua.Application.Modules.Secret.Requests.CreateSecret;

/// <param name="Name">Em maiúsculas, como aparece nas instruções: <c>{segredos.NOME}</c>.</param>
/// <param name="Value">Texto puro, enviado só aqui; nenhuma resposta o devolve.</param>
public record CreateSecretRequest(string Name, string Value, string? Description);
