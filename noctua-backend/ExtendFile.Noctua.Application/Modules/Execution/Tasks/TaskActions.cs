using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.ApproveStep;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RejectStep;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RerunRun;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Execution.Constants;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Execution.Tasks;

// ---------- o que dá para fazer a partir de uma tarefa (RN-K06, RN-K11)

public record RelatedRunResponse(Guid RunId, string Relation);

/// <param name="RunId">A execução que criou a tarefa; nulo nas tarefas manuais.</param>
public record TaskActionsResponse(
    Guid? RunId, Guid? AutomationId, RunState? RunState, bool CanOpenRun, bool CanApprove, bool CanReject, bool CanRerun,
    DateTime? ApprovalExpiresAtUtc, IReadOnlyList<RelatedRunResponse> RelatedRuns);

public record GetTaskActionsQuery(string Kind, Guid Id) : IRequest<ErrorOr<TaskActionsResponse>>;

public record ApproveTaskCommand(string Kind, Guid Id, ApproveRequest Request) : IRequest<ErrorOr<RunResponse>>;

public record RejectTaskCommand(string Kind, Guid Id, RejectRequest Request) : IRequest<ErrorOr<RunResponse>>;

public record RerunTaskCommand(string Kind, Guid Id, RerunRequest Request) : IRequest<ErrorOr<RunResponse>>;

/// <param name="AutomationId">A automação Ativa a disparar, usando a tarefa como entrada.</param>
/// <param name="Variables">Valores das variáveis da automação disparada, além dos <c>tarefa.*</c>.</param>
public record TriggerFromTaskRequest(Guid AutomationId, Dictionary<string, string>? Variables = null);

public record TriggerAutomationFromTaskCommand(string Kind, Guid Id, TriggerFromTaskRequest Request) : IRequest<ErrorOr<RunResponse>>;

public class GetTaskActionsQueryHandler : IRequestHandler<GetTaskActionsQuery, ErrorOr<TaskActionsResponse>>
{
    private readonly TaskLookup _lookup;
    private readonly IUnitOfWork _unitOfWork;

    public GetTaskActionsQueryHandler(TaskLookup lookup, IUnitOfWork unitOfWork)
    {
        _lookup = lookup;
        _unitOfWork = unitOfWork;
    }

    public async Task<ErrorOr<TaskActionsResponse>> Handle(GetTaskActionsQuery query, CancellationToken cancellationToken)
    {
        var task = await _lookup.FindAsync(query.Kind, query.Id, cancellationToken);
        if (task.IsError)
            return task.Errors;

        var related = (await _unitOfWork.RunTaskLinkRepository.ListByTaskAsync(task.Value.Kind, task.Value.Id, cancellationToken))
            .Select(l => new RelatedRunResponse(l.RunId, l.LinkKey == TriggerAutomationFromTaskUseCase.LinkKey ? "triggered" : "origin"))
            .DistinctBy(r => (r.RunId, r.Relation)).ToList();

        var run = task.Value.Content.RunId is { } runId ? await _unitOfWork.RunRepository.GetByIdAsync(runId, cancellationToken) : null;
        if (run is null)
            return new TaskActionsResponse(null, null, null, false, false, false, false, null, related);

        var pending = run.State == RunState.AwaitingApproval ? run.PendingApproval : null;
        return new TaskActionsResponse(
            run.Id, run.AutomationId, run.State, CanOpenRun: true, CanApprove: pending is not null, CanReject: pending is not null,
            CanRerun: run.IsFinal, pending?.ExpiresAtUtc, related);
    }
}

/// <summary>Aprovar, rejeitar e reexecutar pela tarefa são as mesmas ações da execução; só mudam o jeito de achar a execução.</summary>
public class TaskRunActionsHandler :
    IRequestHandler<ApproveTaskCommand, ErrorOr<RunResponse>>,
    IRequestHandler<RejectTaskCommand, ErrorOr<RunResponse>>,
    IRequestHandler<RerunTaskCommand, ErrorOr<RunResponse>>
{
    private readonly TaskLookup _lookup;
    private readonly IMediator _mediator;

    public TaskRunActionsHandler(TaskLookup lookup, IMediator mediator)
    {
        _lookup = lookup;
        _mediator = mediator;
    }

    public Task<ErrorOr<RunResponse>> Handle(ApproveTaskCommand command, CancellationToken cancellationToken)
        => ForRunAsync(command.Kind, command.Id, runId => new ApproveStepCommand(runId, command.Request ?? new ApproveRequest()), cancellationToken);

    public Task<ErrorOr<RunResponse>> Handle(RejectTaskCommand command, CancellationToken cancellationToken)
        => ForRunAsync(command.Kind, command.Id, runId => new RejectStepCommand(runId, command.Request), cancellationToken);

    public Task<ErrorOr<RunResponse>> Handle(RerunTaskCommand command, CancellationToken cancellationToken)
        => ForRunAsync(command.Kind, command.Id, runId => new RerunRunCommand(runId, command.Request ?? new RerunRequest()), cancellationToken);

    private async Task<ErrorOr<RunResponse>> ForRunAsync(
        string kind, Guid id, Func<Guid, IRequest<ErrorOr<RunResponse>>> command, CancellationToken cancellationToken)
    {
        var found = await _lookup.FindRunAsync(kind, id, cancellationToken);
        return found.IsError ? found.Errors : await _mediator.Send(command(found.Value.Run.Id), cancellationToken);
    }
}

// ---------- disparar outra automação com a tarefa como entrada

public class TriggerAutomationFromTaskCommandHandler : IRequestHandler<TriggerAutomationFromTaskCommand, ErrorOr<RunResponse>>
{
    private readonly TriggerAutomationFromTaskUseCase _useCase;

    public TriggerAutomationFromTaskCommandHandler(TriggerAutomationFromTaskUseCase useCase)
    {
        _useCase = useCase;
    }

    public Task<ErrorOr<RunResponse>> Handle(TriggerAutomationFromTaskCommand command, CancellationToken cancellationToken)
        => _useCase.ExecuteAsync(command.Kind, command.Id, command.Request, cancellationToken);
}

public class TriggerAutomationFromTaskUseCase : IUseCase
{
    /// <summary>Chave do vínculo entre a tarefa e a execução disparada a partir dela.</summary>
    public const string LinkKey = "from-task";

    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly TaskLookup _lookup;
    private readonly RunAdmissionService _admission;
    private readonly RunCancellationService _cancellation;

    public TriggerAutomationFromTaskUseCase(
        IUnitOfWork unitOfWork, IClock clock, TaskLookup lookup, RunAdmissionService admission, RunCancellationService cancellation)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _lookup = lookup;
        _admission = admission;
        _cancellation = cancellation;
    }

    public async Task<ErrorOr<RunResponse>> ExecuteAsync(
        string kind, Guid taskId, TriggerFromTaskRequest request, CancellationToken cancellationToken = default)
    {
        var task = await _lookup.FindAsync(kind, taskId, cancellationToken);
        if (task.IsError)
            return task.Errors;

        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(request.AutomationId, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;
        if (automation.Status != AutomationStatus.Active)
            return RunErrors.AutomationNotActive;

        var unknown = (request.Variables?.Keys.AsEnumerable() ?? []).Where(name => automation.Variables.All(v => v.Name != name)).Select(RunErrors.UnknownVariable).ToList();
        if (unknown.Count > 0)
            return unknown;

        // Os dados da tarefa chegam à instrução como {tarefa.titulo}, {tarefa.resumo}, {tarefa.conteudo} e {tarefa.links} (RN-K11).
        var variables = new Dictionary<string, string>(request.Variables ?? []);
        foreach (var (name, value) in Variables(task.Value))
            variables[name] = value;

        var admitted = await _admission.AdmitAsync(
            new AdmissionRequest(automation, TriggerKind.Manual, IsTest: false, Variables: variables), cancellationToken);
        if (admitted.IsError)
            return admitted.Errors;

        // A tarefa registra o vínculo com a nova execução.
        await _unitOfWork.RunTaskLinkRepository.AddAsync(
            RunTaskLink.Create(admitted.Value.Run.Id, automation.Id, LinkKey, task.Value.Kind, task.Value.Id, task.Value.ContainerId, _clock.UtcNow),
            cancellationToken);

        await _unitOfWork.CommitAsync(cancellationToken);
        _cancellation.Signal(admitted.Value.RunsToSignal);

        return RunResponse.From(admitted.Value.Run);
    }

    public static IReadOnlyDictionary<string, string> Variables(TaskInfo task)
    {
        var content = task.Content;
        var links = content.Artifacts.Where(a => a.Kind is TaskArtifactKind.Link or TaskArtifactKind.PullRequest).Select(a => a.Target);

        var body = new List<string>();
        if (!string.IsNullOrWhiteSpace(content.Summary))
            body.Add(content.Summary!);
        body.AddRange(content.Artifacts.Select(a => $"{a.Label}: {a.Target}"));

        return new Dictionary<string, string>
        {
            ["tarefa.titulo"] = content.Title,
            ["tarefa.resumo"] = content.Summary ?? string.Empty,
            ["tarefa.conteudo"] = string.Join('\n', body.Prepend(content.Title)),
            ["tarefa.links"] = string.Join('\n', links)
        };
    }
}
