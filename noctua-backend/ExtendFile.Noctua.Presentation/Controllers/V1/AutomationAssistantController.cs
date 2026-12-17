using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Commands.CreateFromAssistant;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Commands.SendAssistantMessage;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Commands.ValidateAssistantPath;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

[Route("api/v{version:apiVersion}/automation-assistant")]
[ApiVersion("1.0")]
[ApiController]
public class AutomationAssistantController : ControllerBase
{
    private readonly IMediator _mediator;

    public AutomationAssistantController(IMediator mediator) => _mediator = mediator;

    /// <summary>
    /// Um turno da conversa com o assistente. O histórico vem na requisição (nada é guardado no servidor). Devolve uma
    /// pergunta (com pedidos de caminho) ou uma proposta de automação já validada, com o resumo para revisão. Cancelar a
    /// requisição encerra o Claude. Consome o uso do Claude Code da conta.
    /// </summary>
    [HttpPost("messages")]
    [ProducesResponseType(typeof(AssistantReplyResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status502BadGateway)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> SendMessage([FromBody] SendAssistantMessageRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new SendAssistantMessageCommand(request), cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Valida um caminho informado para o assistente (existe, pasta ou repositório git, não é pasta sensível) e devolve só
    /// fatos: tipo, nome, branch padrão e arquivos de projeto reconhecidos. O conteúdo da pasta não é lido.
    /// </summary>
    [HttpPost("paths/validate")]
    [ProducesResponseType(typeof(PathFactsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ValidatePath([FromBody] ValidateAssistantPathRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new ValidateAssistantPathCommand(request), cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Cria como rascunho a automação proposta (nunca ativa): cadastra ou reaproveita os espaços de trabalho pelos caminhos
    /// validados e resolve as pendências. Nome existente exige <c>newName</c> (cria cópia, nunca substitui).
    /// </summary>
    [HttpPost("create")]
    [ProducesResponseType(typeof(AutomationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] CreateFromAssistantRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new CreateFromAssistantCommand(request), cancellationToken)).ToActionResult(this);
}
