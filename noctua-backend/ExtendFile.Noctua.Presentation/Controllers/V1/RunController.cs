using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Callback.Commands;
using ExtendFile.Noctua.Application.Modules.Callback.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.ApproveStep;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.CancelRun;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.ExtendApproval;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RejectStep;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RerunRun;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.ResumePoll;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.ResumeRun;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunTest;
using ExtendFile.Noctua.Application.Modules.Execution.Queries.GetApprovalReview;
using ExtendFile.Noctua.Application.Modules.Execution.Queries.GetQueueStatus;
using ExtendFile.Noctua.Application.Modules.Execution.Queries.GetResumeOptions;
using ExtendFile.Noctua.Application.Modules.Execution.Queries.GetRun;
using ExtendFile.Noctua.Application.Modules.Execution.Queries.GetRunLog;
using ExtendFile.Noctua.Application.Modules.Execution.Queries.GetRunResult;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Application.Modules.Execution.Queries.ListRuns;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Execution;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

[Route("api/v{version:apiVersion}")]
[ApiVersion("1.0")]
[ApiController]
public class RunController : ControllerBase
{
    private readonly IMediator _mediator;

    public RunController(IMediator mediator) => _mediator = mediator;

    /// <summary>Executa agora uma automação Ativa, com valores opcionais para as variáveis só nessa execução</summary>
    [HttpPost("automations/{automationId:guid}/run-now")]
    [ProducesResponseType(typeof(RunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RunNow(Guid automationId, [FromBody] RunAutomationRequest? request, CancellationToken cancellationToken)
        => (await _mediator.Send(new RunNowCommand(automationId, request ?? new RunAutomationRequest()), cancellationToken)).ToActionResult(this);

    /// <summary>Execução de teste de uma automação em Rascunho que só não tem gatilhos; o resultado sai marcado como "teste"</summary>
    [HttpPost("automations/{automationId:guid}/test")]
    [ProducesResponseType(typeof(RunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RunTest(Guid automationId, [FromBody] RunAutomationRequest? request, CancellationToken cancellationToken)
        => (await _mediator.Send(new RunTestCommand(automationId, request ?? new RunAutomationRequest()), cancellationToken)).ToActionResult(this);

    /// <summary>Histórico de execuções com filtros por automação, estado, período (horário real) e etiqueta e pasta da automação (com subpastas, a menos que <c>includeSubfolders=false</c>)</summary>
    [HttpGet("runs")]
    [ProducesResponseType(typeof(PaginedResult<RunSummaryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? automationId, [FromQuery] RunState? state, [FromQuery] DateTime? from, [FromQuery] DateTime? to,
        [FromQuery] string? tag, [FromQuery] Guid? folderId, [FromQuery] bool? includeSubfolders,
        [FromQuery] PaginationParams pagination, CancellationToken cancellationToken)
        => (await _mediator.Send(
            new ListRunsQuery(new RunFilter(automationId, state, ToUtc(from), ToUtc(to), tag, folderId, includeSubfolders ?? true), pagination), cancellationToken)).ToActionResult(this);

    /// <summary>Detalha uma execução: estado, versão usada, gatilho e o retorno de cada etapa</summary>
    [HttpGet("runs/{id:guid}")]
    [ProducesResponseType(typeof(RunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetRunQuery(id), cancellationToken)).ToActionResult(this);

    /// <summary>Resultado final de uma execução terminada: estado, resumo por etapa, artefatos, duração, modelos, consumo, bloqueios e itens não processados</summary>
    [HttpGet("runs/{id:guid}/result")]
    [ProducesResponseType(typeof(RunResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetResult(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetRunResultQuery(id), cancellationToken)).ToActionResult(this);

    /// <summary>Log completo de uma execução (eventos em ordem, com segredos mascarados), paginado</summary>
    [HttpGet("runs/{id:guid}/log")]
    [ProducesResponseType(typeof(PaginedResult<RunLogEntryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetLog(Guid id, [FromQuery] PaginationParams pagination, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetRunLogQuery(id, pagination), cancellationToken)).ToActionResult(this);

    /// <summary>Cancela uma execução não final; a etapa em curso é interrompida e o resultado lista as alterações parciais</summary>
    [HttpPost("runs/{id:guid}/cancel")]
    [ProducesResponseType(typeof(RunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new CancelRunCommand(id), cancellationToken)).ToActionResult(this);

    /// <summary>"Consultar agora": antecipa a próxima consulta de uma etapa de polling em espera; 409 se há consulta em andamento ou a última terminou há menos de 5 s</summary>
    [HttpPost("runs/{id:guid}/steps/{stepRunId:guid}/poll-now")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> PollNow(Guid id, Guid stepRunId, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new ResumePollCommand(id, Manual: true, StepRunId: stepRunId), cancellationToken);
        return result.IsError ? result.ToActionResult(this) : NoContent();
    }

    /// <summary>Callback manual (RN-H40): entrega à espera um corpo e headers escolhidos, dispensa a validação do remetente e consome o token como um callback real; 409 sem espera pendente</summary>
    [HttpPost("runs/{id:guid}/steps/{stepRunId:guid}/callback/simulate")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> SimulateCallback(Guid id, Guid stepRunId, [FromBody] SimulateCallbackRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new SimulateCallbackCommand(id, stepRunId, request), cancellationToken);
        return result.IsError ? result.ToActionResult(this) : NoContent();
    }

    /// <summary>Prorroga a espera de callback pendente, de 1 minuto a 30 dias por vez, até o limite da etapa (RN-H32); 409 com a espera concluída ou no limite</summary>
    [HttpPost("runs/{id:guid}/callback/extend")]
    [ProducesResponseType(typeof(ExtendedCallbackResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ExtendCallback(Guid id, [FromBody] ExtendCallbackRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new ExtendCallbackCommand(id, request), cancellationToken);
        return result.IsError ? result.ToActionResult(this) : Ok(new ExtendedCallbackResponse(result.Value));
    }

    /// <summary>Resumo de efeitos da aprovação pendente: permissões, comandos, sites e espaço de trabalho da etapa que será liberada</summary>
    [HttpGet("runs/{id:guid}/approval/review")]
    [ProducesResponseType(typeof(ApprovalReviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ApprovalReview(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetApprovalReviewQuery(id), cancellationToken)).ToActionResult(this);

    /// <summary>Aprova a execução que aguarda aprovação, opcionalmente corrigindo a saída da etapa anterior (a versão editada vale para as seguintes)</summary>
    [HttpPost("runs/{id:guid}/approval/approve")]
    [ProducesResponseType(typeof(RunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Approve(Guid id, [FromBody] ApproveRequest? request, CancellationToken cancellationToken)
        => (await _mediator.Send(new ApproveStepCommand(id, request ?? new ApproveRequest()), cancellationToken)).ToActionResult(this);

    /// <summary>Rejeita: <c>End</c> encerra a execução como Rejeitada (motivo opcional); <c>Redo</c> pede para refazer a etapa anterior (comentário obrigatório, com limite de refações por execução)</summary>
    [HttpPost("runs/{id:guid}/approval/reject")]
    [ProducesResponseType(typeof(RunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Reject(Guid id, [FromBody] RejectRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new RejectStepCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Prorroga o prazo da aprovação pendente (1 minuto a 30 dias), até o limite de prorrogações da ligação; o aviso de 1 h antes é reagendado</summary>
    [HttpPost("runs/{id:guid}/approval/extend")]
    [ProducesResponseType(typeof(RunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ExtendApproval(Guid id, [FromBody] ExtendApprovalRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new ExtendApprovalCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Reexecuta uma execução final do início ou, com <c>fromFailedStep</c>, da etapa em que parou, reaproveitando as saídas anteriores</summary>
    [HttpPost("runs/{id:guid}/rerun")]
    [ProducesResponseType(typeof(RunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Rerun(Guid id, [FromBody] RerunRequest? request, CancellationToken cancellationToken)
        => (await _mediator.Send(new RerunRunCommand(id, request ?? new RerunRequest()), cancellationToken)).ToActionResult(this);

    /// <summary>Etapas a partir das quais uma execução terminada pode ser retomada, com o que seria reaproveitado e os efeitos externos já feitos</summary>
    [HttpGet("runs/{id:guid}/resume-options")]
    [ProducesResponseType(typeof(ResumeOptionsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ResumeOptions(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetResumeOptionsQuery(id), cancellationToken)).ToActionResult(this);

    /// <summary>Retoma uma execução terminada a partir de qualquer etapa que ela percorreu, reaproveitando as saídas anteriores, com ajustes só para a nova execução</summary>
    [HttpPost("runs/{id:guid}/resume")]
    [ProducesResponseType(typeof(RunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Resume(Guid id, [FromBody] ResumeRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new ResumeRunCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Execuções rodando, na fila e em espera, limite simultâneo e pausa por limite de uso</summary>
    [HttpGet("runs/queue")]
    [ProducesResponseType(typeof(QueueStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Queue(CancellationToken cancellationToken)
        => (await _mediator.Send(new GetQueueStatusQuery(), cancellationToken)).ToActionResult(this);

    private static DateTime? ToUtc(DateTime? value)
        => value is { } date ? date.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(date, DateTimeKind.Utc) : date.ToUniversalTime() : null;
}
