namespace ExtendFile.Noctua.Application.Modules.Instance.Responses;

/// <summary>O mínimo que a interface precisa saber antes de ter um token: se mostra a configuração inicial.</summary>
public record PublicInstanceStatusResponse(bool Configured);
