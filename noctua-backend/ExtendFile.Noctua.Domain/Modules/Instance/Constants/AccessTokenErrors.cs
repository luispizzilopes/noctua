using ErrorOr;

namespace ExtendFile.Noctua.Domain.Modules.Instance.Constants;

public static class AccessTokenErrors
{
    public static readonly Error AlreadyConfigured = Error.Conflict(
        "Instance.AlreadyConfigured",
        "A instância já foi configurada. Para gerar um novo token, use a rotação de token ou, se o perdeu, \"Perdi o token\" na tela de acesso (ou o comando --reset-token).");

    public static readonly Error Invalid = Error.Unauthorized(
        "AccessToken.Invalid",
        "Token de acesso inválido ou revogado.");

    public static readonly Error AlreadyRevoked = Error.Conflict(
        "AccessToken.AlreadyRevoked",
        "O token de acesso já foi revogado.");

    public static readonly Error InvalidHash = Error.Validation(
        "AccessToken.Hash",
        "O hash do token de acesso deve ter 64 caracteres hexadecimais.");

    public static readonly Error NotConfigured = Error.Unauthorized(
        "Instance.NotConfigured",
        "A instância ainda não foi configurada.");
}
