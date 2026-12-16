using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Automation.Commands.PauseAutomation;

/// <param name="CancelRunning">Pausa cancelando as execuções não finais; falso deixa terminarem (RN-A07).</param>
public record PauseAutomationCommand(Guid Id, bool CancelRunning = false) : IRequest<ErrorOr<AutomationResponse>>;
