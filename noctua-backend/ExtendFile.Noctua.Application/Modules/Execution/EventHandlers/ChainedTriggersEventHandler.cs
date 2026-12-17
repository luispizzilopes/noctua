using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Events;
using ExtendFile.Noctua.Domain.Modules.Execution.Services.Conditions;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.EventHandlers;

/// <summary>
/// Gatilho encadeado (RN-S11): quando uma execução que não é de teste termina, admite uma execução de cada automação Ativa
/// encadeada a ela cuja condição opcional seja verdadeira, com o resultado da origem em <c>{origem.*}</c>. A condição olha o
/// estado final (por status) ou os campos do resultado final; a pergunta em linguagem natural também vale.
/// </summary>
public class ChainedTriggersEventHandler : INotificationHandler<RunFinished>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly RunAdmissionService _admission;
    private readonly RunCancellationService _cancellation;
    private readonly IReadOnlyDictionary<ConditionKind, IConditionEvaluator> _evaluators;

    public ChainedTriggersEventHandler(
        IUnitOfWork unitOfWork, RunAdmissionService admission, RunCancellationService cancellation, IEnumerable<IConditionEvaluator> evaluators)
    {
        _unitOfWork = unitOfWork;
        _admission = admission;
        _cancellation = cancellation;
        _evaluators = evaluators.ToDictionary(e => e.Kind);
    }

    public async Task Handle(RunFinished notification, CancellationToken cancellationToken)
    {
        if (notification.IsTest || !OriginResults.Chains(notification.State))
            return;

        var targets = await _unitOfWork.AutomationRepository.ListActiveChainedFromAsync(notification.AutomationId, cancellationToken);
        if (targets.Count == 0)
            return;

        var origin = await _unitOfWork.RunRepository.GetByIdAsync(notification.RunId, cancellationToken);
        if (origin is null)
            return;

        var result = OriginResults.Of(origin);
        var toSignal = new List<Guid>();
        var admitted = false;

        foreach (var target in targets)
        {
            // Uma execução por automação, pelo primeiro gatilho encadeado cuja condição vale.
            foreach (var trigger in target.Triggers.Where(t => t.Type == TriggerType.Chained && t.SourceAutomationId == notification.AutomationId))
            {
                if (trigger.Schedule.ChainCondition is { } condition
                    && !(await _evaluators[condition.Kind].EvaluateAsync(condition, result.View, cancellationToken)).Result)
                    continue;

                var admission = await _admission.AdmitAsync(
                    new AdmissionRequest(target, TriggerKind.Chained, IsTest: false, Variables: result.Variables, OriginRunId: origin.Id, TriggerId: trigger.Id),
                    cancellationToken);
                if (admission.IsError)
                    break;

                toSignal.AddRange(admission.Value.RunsToSignal);
                admitted = true;
                break;
            }
        }

        if (admitted)
        {
            await _unitOfWork.CommitAsync(cancellationToken);
            _cancellation.Signal(toSignal);
        }
    }
}
