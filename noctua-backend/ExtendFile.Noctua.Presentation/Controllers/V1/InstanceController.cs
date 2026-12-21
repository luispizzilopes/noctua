using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Instance.Commands.RefreshClaudeUsage;
using ExtendFile.Noctua.Application.Modules.Instance.Commands.RotateAccessToken;
using ExtendFile.Noctua.Application.Modules.Instance.Commands.TestClaudeModel;
using ExtendFile.Noctua.Application.Modules.Instance.Commands.SetupInstance;
using ExtendFile.Noctua.Application.Modules.Instance.Queries.GetClaudeUsage;
using ExtendFile.Noctua.Application.Modules.Instance.Queries.GetGitProfile;
using ExtendFile.Noctua.Application.Modules.Instance.Queries.GetInstalledTools;
using ExtendFile.Noctua.Application.Modules.Instance.Queries.GetInstanceHealth;
using ExtendFile.Noctua.Application.Modules.Instance.Queries.GetInstanceStatus;
using ExtendFile.Noctua.Application.Modules.Instance.Queries.GetMcpServers;
using ExtendFile.Noctua.Application.Modules.Instance.Queries.GetPublicInstanceStatus;
using ExtendFile.Noctua.Application.Modules.Instance.Requests.TestClaudeModel;
using ExtendFile.Noctua.Application.Modules.Instance.Responses;
using ExtendFile.Noctua.Presentation.Extensions;
using ExtendFile.Noctua.Presentation.Filters;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

[Route("api/v{version:apiVersion}/instance")]
[ApiVersion("1.0")]
[ApiController]
public class InstanceController : ControllerBase
{
    private readonly IMediator _mediator;

    public InstanceController(IMediator mediator) => _mediator = mediator;

    /// <summary>Indica se a instância está no ar</summary>
    [HttpGet("health")]
    [ProducesResponseType(typeof(InstanceHealthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Health(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetInstanceHealthQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Informa se a configuração inicial já foi feita (único dado público da API)</summary>
    [HttpGet("status/public")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(PublicInstanceStatusResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> PublicStatus(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetPublicInstanceStatusQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Versão, pasta de dados, fuso da instância e o estado do Claude Code (instalado, acesso, pronto)</summary>
    [HttpGet("status")]
    [ProducesResponseType(typeof(InstanceStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Status(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new GetInstanceStatusQuery(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Configuração inicial: gera o token de acesso local. O token é devolvido uma única vez;
    /// só o hash fica guardado. Recusada se a instância já foi configurada.
    /// </summary>
    [HttpPost("setup")]
    [AllowAnonymous]
    [LocalOriginOnly]
    [ProducesResponseType(typeof(AccessTokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Setup(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new SetupInstanceCommand(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>Gera um novo token e invalida o atual, inclusive conexões abertas do hub</summary>
    [HttpPost("token/rotate")]
    [ProducesResponseType(typeof(AccessTokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RotateToken(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new RotateAccessTokenCommand(), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Token para este navegador, sem a pessoa fazer nada: a interface pede um quando não tem token ou o dele foi recusado
    /// (outro navegador, dados do site apagados). Não invalida os tokens que já existem. Só aceita a interface local, como a
    /// configuração inicial, que também faz quando a instância ainda não foi configurada.
    /// </summary>
    [HttpPost("session")]
    [AllowAnonymous]
    [LocalOriginOnly]
    [ProducesResponseType(typeof(AccessTokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> StartSession(CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new SetupInstanceCommand(JoinExisting: true), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// Testa um modelo com uma chamada mínima ao Claude Code (consome um pouco do uso da conta; só roda sob
    /// demanda). Modelo recusado volta como <c>accepted: false</c> com a mensagem do próprio Claude Code.
    /// </summary>
    [HttpPost("claude/test-model")]
    [ProducesResponseType(typeof(ClaudeModelTestResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> TestClaudeModel([FromBody] TestClaudeModelRequest request, CancellationToken cancellationToken)
    {
        var result = await _mediator.Send(new TestClaudeModelCommand(request), cancellationToken);
        return result.ToActionResult(this);
    }

    /// <summary>
    /// O uso do plano do Claude (sessão de 5 horas e semana) como o Claude Code informou na última chamada. Não consulta o
    /// Claude: o valor só muda quando alguma chamada acontece, e vem com a hora da leitura.
    /// </summary>
    [HttpGet("claude/usage")]
    [ProducesResponseType(typeof(ClaudeUsageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ClaudeUsage(CancellationToken cancellationToken)
        => (await _mediator.Send(new GetClaudeUsageQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>Atualiza o uso do plano com uma chamada mínima ao Claude Code (gasta uma fração ínfima do uso, só sob demanda).</summary>
    [HttpPost("claude/usage/refresh")]
    [ProducesResponseType(typeof(ClaudeUsageResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshClaudeUsage(CancellationToken cancellationToken)
        => (await _mediator.Send(new RefreshClaudeUsageCommand(), cancellationToken)).ToActionResult(this);

    /// <summary>O nome e o e-mail que o git da máquina usa nos commits. Nulos quando não há perfil configurado.</summary>
    [HttpGet("git-profile")]
    [ProducesResponseType(typeof(GitProfileResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GitProfile(CancellationToken cancellationToken)
        => (await _mediator.Send(new GetGitProfileQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Linguagens, gerenciadores de pacotes e ferramentas instalados na máquina (versão de cada uma), com os comandos para liberar
    /// nas permissões de uma etapa. Roda <c>--version</c> só nos programas do catálogo.
    /// </summary>
    [HttpGet("tools")]
    [ProducesResponseType(typeof(InstalledToolsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> InstalledTools(CancellationToken cancellationToken)
        => (await _mediator.Send(new GetInstalledToolsQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>
    /// As integrações (MCP) do Claude Code da máquina e o estado de cada uma. O Claude Code testa a conexão de cada servidor,
    /// então pode levar alguns segundos. Conflito se o Claude Code não está instalado.
    /// </summary>
    [HttpGet("mcp")]
    [ProducesResponseType(typeof(McpServersResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> McpServers(CancellationToken cancellationToken)
        => (await _mediator.Send(new GetMcpServersQuery(), cancellationToken)).ToActionResult(this);
}
