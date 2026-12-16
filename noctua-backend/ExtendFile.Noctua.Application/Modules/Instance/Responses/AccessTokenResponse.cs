namespace ExtendFile.Noctua.Application.Modules.Instance.Responses;

/// <summary>Token completo. Só existe nesta resposta: depois dela, apenas o hash fica guardado.</summary>
public record AccessTokenResponse(string Token);
