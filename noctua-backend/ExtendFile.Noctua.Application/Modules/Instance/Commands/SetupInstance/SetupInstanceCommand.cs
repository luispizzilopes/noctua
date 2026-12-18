using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Instance.Commands.SetupInstance;

/// <param name="JoinExisting">
/// Instância já configurada: emite um token a mais, para outro navegador, sem invalidar os existentes
/// e sem refazer a configuração. Sem isso, configurar de novo é recusado (409).
/// </param>
public record SetupInstanceCommand(bool JoinExisting = false) : IRequest<ErrorOr<AccessTokenResponse>>;
