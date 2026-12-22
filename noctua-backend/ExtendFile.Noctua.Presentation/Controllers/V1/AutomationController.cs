using Asp.Versioning;
using ExtendFile.Noctua.Application.Modules.Automation.Commands.ActivateAutomation;
using ExtendFile.Noctua.Application.Modules.Automation.Commands.ArchiveAutomation;
using ExtendFile.Noctua.Application.Modules.Automation.Commands.CreateAutomation;
using ExtendFile.Noctua.Application.Modules.Automation.Commands.CreateAutomationFromTemplate;
using ExtendFile.Noctua.Application.Modules.Automation.Commands.DeleteAutomation;
using ExtendFile.Noctua.Application.Modules.Automation.Commands.DuplicateAutomation;
using ExtendFile.Noctua.Application.Modules.Automation.Commands.PauseAutomation;
using ExtendFile.Noctua.Application.Modules.Automation.Commands.RestoreAutomationVersion;
using ExtendFile.Noctua.Application.Modules.Automation.Commands.ResumeAutomation;
using ExtendFile.Noctua.Application.Modules.Automation.Commands.UnarchiveAutomation;
using ExtendFile.Noctua.Application.Modules.Portability.Commands.ResolvePendency;
using ExtendFile.Noctua.Application.Modules.Portability.Requests;
using ExtendFile.Noctua.Application.Modules.Automation.Commands.UpdateAutomation;
using ExtendFile.Noctua.Application.Modules.Automation.Queries.DiffAutomationVersions;
using ExtendFile.Noctua.Application.Modules.Automation.Queries.GetAutomation;
using ExtendFile.Noctua.Application.Modules.Automation.Queries.GetNextOccurrences;
using ExtendFile.Noctua.Application.Modules.Automation.Queries.ListAutomations;
using ExtendFile.Noctua.Application.Modules.Automation.Queries.ListAutomationTemplates;
using ExtendFile.Noctua.Application.Modules.Automation.Queries.ListAutomationVersions;
using ExtendFile.Noctua.Application.Modules.Automation.Requests;
using ExtendFile.Noctua.Application.Modules.Notification.Commands;
using ExtendFile.Noctua.Application.Modules.Organization.Commands;
using ExtendFile.Noctua.Application.Modules.Organization.Requests;
using ExtendFile.Noctua.Application.Modules.Organization.Responses;
using ExtendFile.Noctua.Application.Modules.Notification.Queries;
using ExtendFile.Noctua.Application.Modules.Notification.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Automation;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Presentation.Extensions;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace ExtendFile.Noctua.Presentation.Controllers.V1;

[Route("api/v{version:apiVersion}/automations")]
[ApiVersion("1.0")]
[ApiController]
public class AutomationController : ControllerBase
{
    /// <summary>Tamanho máximo da definição enviada de uma vez (1 MB).</summary>
    private const long MaxDocumentBytes = 1_048_576;

    private readonly IMediator _mediator;

    public AutomationController(IMediator mediator) => _mediator = mediator;

    // ---------- consulta

    /// <summary>
    /// Lista as automações com filtros por estado, etiqueta, pasta (com subpastas, a menos que <c>includeSubfolders=false</c>),
    /// sem pasta (<c>unfiled=true</c>) e texto no nome (as excluídas não aparecem)
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(PaginedResult<AutomationSummaryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromQuery] AutomationStatus? status, [FromQuery] string? tag, [FromQuery] string? search,
        [FromQuery] Guid? folderId, [FromQuery] bool? includeSubfolders, [FromQuery] bool unfiled,
        [FromQuery] PaginationParams pagination, CancellationToken cancellationToken)
        => (await _mediator.Send(
            new ListAutomationsQuery(new AutomationFilter(status, tag, search, folderId, includeSubfolders ?? true, unfiled), pagination), cancellationToken)).ToActionResult(this);

    /// <summary>Modelos prontos: "Pesquisa diária", "Pesquisa → Plano → PR" e "Atualizar planilha"</summary>
    [HttpGet("templates")]
    [ProducesResponseType(typeof(IReadOnlyList<AutomationTemplateResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ListTemplates(CancellationToken cancellationToken)
        => (await _mediator.Send(new ListAutomationTemplatesQuery(), cancellationToken)).ToActionResult(this);

    /// <summary>Detalha uma automação: definição completa e o que falta para ativar</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(AutomationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetAutomationQuery(id), cancellationToken)).ToActionResult(this);

    /// <summary>As próximas 5 execuções previstas, juntando todos os gatilhos, no fuso de cada um (inclui o deslocamento do horário de verão)</summary>
    [HttpGet("{id:guid}/next-occurrences")]
    [ProducesResponseType(typeof(NextOccurrencesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> NextOccurrences(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetNextOccurrencesQuery(id), cancellationToken)).ToActionResult(this);

    // ---------- notificações da automação (RN-N06, RN-N09)

    /// <summary>Quais tipos de notificação estão ligados nesta automação e se ela está silenciada</summary>
    [HttpGet("{id:guid}/notification-preferences")]
    [ProducesResponseType(typeof(NotificationSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetNotificationPreferences(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new GetNotificationSettingsQuery(id), cancellationToken)).ToActionResult(this);

    /// <summary>Liga ou desliga tipos de notificação da automação; os de prioridade alta não podem ser desligados (400), só silenciados</summary>
    [HttpPut("{id:guid}/notification-preferences")]
    [ProducesResponseType(typeof(NotificationSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> UpdateNotificationPreferences(Guid id, [FromBody] UpdateNotificationPreferencesRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new UpdateNotificationPreferencesCommand(id, request), cancellationToken)).ToActionResult(this);

    /// <summary>Silencia as notificações da automação por 1 hora, 1 dia ou até reativar (continuam registradas, sem alerta); <c>Off</c> volta a alertar</summary>
    [HttpPost("{id:guid}/notifications/mute")]
    [ProducesResponseType(typeof(NotificationSettingsResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> MuteNotifications(Guid id, [FromBody] MuteNotificationsRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new MuteAutomationNotificationsCommand(id, request), cancellationToken)).ToActionResult(this);

    // ---------- organização em lote (RN-A21)

    /// <summary>
    /// Ativa, pausa, move de pasta ou etiqueta várias automações de uma vez: por seleção, pasta (com subpastas) ou etiqueta.
    /// Devolve o resultado de cada uma; a falha de uma (ex.: espaço de trabalho inexistente ao ativar) não impede as demais.
    /// Pausar não interrompe execuções em andamento. Nunca exclui.
    /// </summary>
    [HttpPost("bulk")]
    [ProducesResponseType(typeof(BulkAutomationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Bulk([FromBody] BulkAutomationRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new BulkAutomationCommand(request), cancellationToken)).ToActionResult(this);

    // ---------- cadastro

    /// <summary>
    /// Cria uma automação como Rascunho a partir da definição inteira (etapas, ligações e gatilhos). Salva mesmo
    /// incompleta; <c>activationProblems</c> lista o que falta para ativar. Erros de validação voltam todos de uma vez,
    /// com o caminho do campo (ex.: <c>steps[2].links[0].condition</c>).
    /// </summary>
    [HttpPost]
    [RequestSizeLimit(MaxDocumentBytes)]
    [ProducesResponseType(typeof(AutomationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Create([FromBody] AutomationDocument document, CancellationToken cancellationToken)
        => (await _mediator.Send(new CreateAutomationCommand(document), cancellationToken)).ToActionResult(this);

    /// <summary>Cria um Rascunho a partir de um modelo pronto; espaço de trabalho e destino ficam pendentes</summary>
    [HttpPost("from-template")]
    [ProducesResponseType(typeof(AutomationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateFromTemplate([FromBody] CreateFromTemplateRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new CreateAutomationFromTemplateCommand(request), cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Substitui a definição pelo documento inteiro. Em automação já ativada alguma vez, cada alteração gera uma nova
    /// versão. Arquivada: 409.
    /// </summary>
    [HttpPut("{id:guid}")]
    [RequestSizeLimit(MaxDocumentBytes)]
    [ProducesResponseType(typeof(AutomationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Update(Guid id, [FromBody] AutomationDocument document, CancellationToken cancellationToken)
        => (await _mediator.Send(new UpdateAutomationCommand(id, document), cancellationToken)).ToActionResult(this);

    /// <summary>Copia a automação como Rascunho "&lt;nome&gt; (cópia)", sem histórico; o modo "sem restrições" não é copiado</summary>
    [HttpPost("{id:guid}/duplicate")]
    [ProducesResponseType(typeof(AutomationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Duplicate(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new DuplicateAutomationCommand(id), cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Exclui a automação. Exige <c>confirm: true</c> e a escolha <c>keepHistory</c> (manter ou apagar o histórico e as
    /// tarefas geradas).
    /// </summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Delete(Guid id, [FromBody] DeleteAutomationRequest request, CancellationToken cancellationToken)
        => (await _mediator.Send(new DeleteAutomationCommand(id, request), cancellationToken)).ToActionResult(this);

    // ---------- estados

    /// <summary>Ativa (de Rascunho, Pausada ou Suspensa por erro) se tudo o que a ativação exige estiver em ordem; senão 400 com todos os motivos</summary>
    [HttpPost("{id:guid}/activate")]
    [ProducesResponseType(typeof(AutomationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Activate(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new ActivateAutomationCommand(id), cancellationToken)).ToActionResult(this);

    /// <summary>
    /// Pausa uma automação ativa: mantém configuração e histórico, e os gatilhos deixam de disparar. Com execução não final,
    /// <c>cancelRunning=true</c> cancela essas execuções; o padrão deixa que terminem (RN-A07).
    /// </summary>
    [HttpPost("{id:guid}/pause")]
    [ProducesResponseType(typeof(AutomationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Pause(Guid id, [FromQuery] bool cancelRunning, CancellationToken cancellationToken)
        => (await _mediator.Send(new PauseAutomationCommand(id, cancelRunning), cancellationToken)).ToActionResult(this);

    /// <summary>Retoma uma automação Pausada ou Suspensa por erro, com a mesma validação da ativação</summary>
    [HttpPost("{id:guid}/resume")]
    [ProducesResponseType(typeof(AutomationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Resume(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new ResumeAutomationCommand(id), cancellationToken)).ToActionResult(this);

    /// <summary>Arquiva: fica só para consulta do histórico e não pode ser editada até ser restaurada</summary>
    [HttpPost("{id:guid}/archive")]
    [ProducesResponseType(typeof(AutomationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Archive(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new ArchiveAutomationCommand(id), cancellationToken)).ToActionResult(this);

    /// <summary>Restaura uma automação arquivada para Rascunho</summary>
    [HttpPost("{id:guid}/unarchive")]
    [ProducesResponseType(typeof(AutomationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Unarchive(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new UnarchiveAutomationCommand(id), cancellationToken)).ToActionResult(this);

    // ---------- pendências da importação

    /// <summary>
    /// Resolve uma pendência deixada pela importação. De espaço de trabalho: informe <c>workspaceId</c> (cadastrado e do tipo
    /// esperado); as etapas afetadas passam a usá-lo. De segredo: sem corpo; só confirma que ele existe no cofre.
    /// Enquanto houver pendência, a ativação é recusada.
    /// </summary>
    [HttpPost("{id:guid}/pendencies/{pendencyId:guid}/resolve")]
    [ProducesResponseType(typeof(AutomationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ResolvePendency(
        Guid id, Guid pendencyId, [FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] ResolvePendencyRequest? request,
        CancellationToken cancellationToken)
        => (await _mediator.Send(new ResolvePendencyCommand(id, pendencyId, request ?? new ResolvePendencyRequest()), cancellationToken)).ToActionResult(this);

    // ---------- versões

    /// <summary>Versões da automação, da mais nova para a mais antiga</summary>
    [HttpGet("{id:guid}/versions")]
    [ProducesResponseType(typeof(IReadOnlyList<AutomationVersionResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ListVersions(Guid id, CancellationToken cancellationToken)
        => (await _mediator.Send(new ListAutomationVersionsQuery(id), cancellationToken)).ToActionResult(this);

    /// <summary>Diferenças por campo entre duas versões: automação, etapas, ligações e gatilhos adicionados, removidos ou alterados</summary>
    [HttpGet("{id:guid}/versions/diff")]
    [ProducesResponseType(typeof(IReadOnlyList<DiffEntry>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> DiffVersions(Guid id, [FromQuery] int from, [FromQuery] int to, CancellationToken cancellationToken)
        => (await _mediator.Send(new DiffAutomationVersionsQuery(id, from, to), cancellationToken)).ToActionResult(this);

    /// <summary>Restaura uma versão anterior como nova edição: gera uma nova versão com o conteúdo restaurado</summary>
    [HttpPost("{id:guid}/versions/{number:int}/restore")]
    [ProducesResponseType(typeof(AutomationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RestoreVersion(Guid id, int number, CancellationToken cancellationToken)
        => (await _mediator.Send(new RestoreAutomationVersionCommand(id, number), cancellationToken)).ToActionResult(this);
}
