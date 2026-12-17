using ExtendFile.Noctua.Application.Modules.Email.Services;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Email.EventHandlers;

/// <summary>
/// Quando uma execução termina, envia o e-mail configurado na automação, se o resultado for um dos escolhidos. Roda depois do commit
/// da execução e nunca a derruba: o resultado do envio (ou o motivo da falha) fica registrado na própria configuração.
/// </summary>
public class AutomationEmailEventHandler : INotificationHandler<RunFinished>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly EmailDispatcher _dispatcher;
    private readonly IClock _clock;
    private readonly ILoggerManager _logger;

    public AutomationEmailEventHandler(IUnitOfWork unitOfWork, EmailDispatcher dispatcher, IClock clock, ILoggerManager logger)
    {
        _unitOfWork = unitOfWork;
        _dispatcher = dispatcher;
        _clock = clock;
        _logger = logger.ForContext<AutomationEmailEventHandler>();
    }

    public async Task Handle(RunFinished notification, CancellationToken cancellationToken)
    {
        try
        {
            var rule = await _unitOfWork.AutomationEmailRepository.GetByAutomationAsync(notification.AutomationId, cancellationToken);
            if (rule is null || !rule.Enabled || !rule.ShouldSendFor(notification.State))
                return;

            // Automação excluída: a configuração fica órfã e não envia nada.
            if (await _unitOfWork.AutomationRepository.GetByIdAsync(notification.AutomationId, cancellationToken) is null)
                return;

            var run = await _unitOfWork.RunRepository.GetByIdAsync(notification.RunId, cancellationToken);
            if (run is null)
                return;

            var sent = await _dispatcher.SendForRunAsync(rule, run, cancellationToken);
            if (sent.IsError)
            {
                var reason = string.Join(" ", sent.Errors.Select(e => e.Description));
                _logger.LogWarn("E-mail da automação {Automation} não enviado: {Reason}", notification.AutomationId, reason);
                rule.RecordFailure(reason, _clock.UtcNow);
            }
            else
            {
                rule.RecordSent(_clock.UtcNow);
            }

            await _unitOfWork.CommitAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Falha ao enviar o e-mail da execução {Run}.", notification.RunId);
        }
    }
}
