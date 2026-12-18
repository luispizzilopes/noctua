using ErrorOr;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Commands.ResetAccessToken;

/// <summary>Apaga os tokens para refazer a configuração inicial. Só é enviado pela linha de comando ou pela tela de acesso da própria máquina.</summary>
public record ResetAccessTokenCommand : IRequest<ErrorOr<int>>;
