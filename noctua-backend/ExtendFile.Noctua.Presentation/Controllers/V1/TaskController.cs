using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Application.Modules.Execution.Tasks;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

/// <summary>
/// Ações a partir de uma tarefa gerada por execução (RN-K06, RN-K11). <c>kind</c> é <c>card</c> ou <c>todo-item</c>; a tarefa
/// aponta para a execução que a criou, então não é preciso saber o quadro ou a lista.
/// </summary>
[Route("api/v{version:apiVersion}/tasks")]
[ApiVersion("1.0")]
[ApiController]
public class TaskController : ControllerBase
{
    private readonly IMediator _mediator;

    public TaskController(IMediator mediator) => _mediator = mediator;

    /// <summary>O que dá para fazer a partir da tarefa: abrir a execução, aprovar ou rejeitar (quando pendente), reexecutar e as execuções ligadas a ela</summary>
    [HttpGet("{kind}/{id:guid}/actions")]
    [ProducesResponseType(typeof(TaskActionsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Actions(string kind, Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetTaskActionsQuery(kind, id), cancellationToken)).ToActionResult(this);

    /// <summary>Aprova a execução da tarefa, opcionalmente corrigindo a saída da etapa anterior</summary>
    [HttpPost("{kind}/{id:guid}/approve")]
    [ProducesResponseType(typeof(RunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Approve(string kind, Guid id, [FromBody] ApproveRequest? request, CancellationToken cancellationToken)
        => (await _mediator.Send(new ApproveTaskCommand(kind, id, request ?? new ApproveRequest()), cancellationToken)).ToActionResult(this);

    /// <summary>Rejeita a execução da tarefa: <c>End</c> encerra; <c>Redo</c> pede para refazer (comentário obrigatório, com limite de refações)</summary>
    [HttpPost("{kind}/{id:guid}/reject")]
    [ProducesResponseType(typeof(RunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Reject(string kind, Guid id, [FromBody] RejectRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new RejectTaskCommand(kind, id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Reexecuta a execução que gerou a tarefa (do início ou, com <c>fromFailedStep</c>, da etapa em que parou)</summary>
    [HttpPost("{kind}/{id:guid}/rerun")]
    [ProducesResponseType(typeof(RunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Rerun(string kind, Guid id, [FromBody] RerunRequest? request, CancellationToken cancellationToken)
        => (await _mediator.Send(new RerunTaskCommand(kind, id, request ?? new RerunRequest()), cancellationToken)).ToActionResult(this);

    /// <summary>Dispara outra automação Ativa usando a tarefa como entrada: título, resumo, conteúdo e links ficam em <c>{tarefa.titulo}</c>, <c>{tarefa.resumo}</c>, <c>{tarefa.conteudo}</c> e <c>{tarefa.links}</c></summary>
    [HttpPost("{kind}/{id:guid}/trigger-automation")]
    [ProducesResponseType(typeof(RunResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> TriggerAutomation(string kind, Guid id, [FromBody] TriggerFromTaskRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new TriggerAutomationFromTaskCommand(kind, id, request), cancellationToken)).ToActionResult(this);
}
