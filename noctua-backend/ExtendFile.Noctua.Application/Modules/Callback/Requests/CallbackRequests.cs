namespace ExtendFile.Noctua.Application.Modules.Callback.Requests;

/// <summary>
/// O que chegou na rota pública do callback (RN-H36). O token nunca aparece em texto: <see cref="ToString"/> o esconde, para nenhum
/// log, trace ou mensagem de erro o carregar (RN-H44).
/// </summary>
public sealed record ReceiveCallbackRequest(
    string Token,
    byte[] Body,
    string? ContentType,
    IReadOnlyDictionary<string, string> Headers,
    IReadOnlyDictionary<string, string> Query)
{
    public override string ToString() => $"ReceiveCallbackRequest {{ Token = ••••, Bytes = {Body.Length} }}";
}

/// <summary>Callback manual (RN-H40): o corpo e os headers que o usuário escolheu.</summary>
public record SimulateCallbackRequest(string? Body = null, string? ContentType = null, IReadOnlyDictionary<string, string>? Headers = null);

/// <summary>Prorrogação da espera (RN-H32): de 1 minuto a 30 dias por vez.</summary>
public record ExtendCallbackRequest(int Minutes);

/// <summary>O novo prazo da espera depois de prorrogar.</summary>
public record ExtendedCallbackResponse(DateTime ExpiresAtUtc);
