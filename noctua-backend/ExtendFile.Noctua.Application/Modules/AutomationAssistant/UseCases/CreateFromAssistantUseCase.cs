using System.Text;
using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Requests;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.DeleteAutomation;
using ExtendFile.Noctua.Application.Modules.Automation.UseCases.GetAutomation;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Constants;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;
using ExtendFile.Noctua.Application.Modules.Portability.Requests;
using ExtendFile.Noctua.Application.Modules.Portability.UseCases.AnalyzeImport;
using ExtendFile.Noctua.Application.Modules.Portability.UseCases.ConfirmImport;
using ExtendFile.Noctua.Application.Modules.Portability.UseCases.ResolvePendency;
using ExtendFile.Noctua.Application.Modules.Workspace.Requests.CreateWorkspace;
using ExtendFile.Noctua.Application.Modules.Workspace.UseCases.CreateWorkspace;
using ExtendFile.Noctua.Application.Modules.Workspace.UseCases.DeleteWorkspace;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.UseCases;

/// <summary>
/// Cria a automação proposta como rascunho (RN-I08): confere de novo a guarda e o hash do que foi revisado, cadastra ou
/// reaproveita os espaços de trabalho pelos caminhos validados, importa (cópia se o nome existir, nunca substitui) e resolve
/// as pendências. Nunca ativa. Se algo falha depois de criar, desfaz o que este pedido criou.
/// </summary>
public class CreateFromAssistantUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly AssistantPathService _paths;
    private readonly AnalyzeImportUseCase _analyze;
    private readonly ConfirmImportUseCase _confirm;
    private readonly ResolvePendencyUseCase _resolvePendency;
    private readonly CreateWorkspaceUseCase _createWorkspace;
    private readonly DeleteWorkspaceUseCase _deleteWorkspace;
    private readonly DeleteAutomationUseCase _deleteAutomation;
    private readonly GetAutomationUseCase _getAutomation;
    private readonly AssistantEditService _edit;

    public CreateFromAssistantUseCase(
        IUnitOfWork unitOfWork,
        AssistantPathService paths,
        AnalyzeImportUseCase analyze,
        ConfirmImportUseCase confirm,
        ResolvePendencyUseCase resolvePendency,
        CreateWorkspaceUseCase createWorkspace,
        DeleteWorkspaceUseCase deleteWorkspace,
        DeleteAutomationUseCase deleteAutomation,
        GetAutomationUseCase getAutomation,
        AssistantEditService edit)
    {
        _edit = edit;
        _unitOfWork = unitOfWork;
        _paths = paths;
        _analyze = analyze;
        _confirm = confirm;
        _resolvePendency = resolvePendency;
        _createWorkspace = createWorkspace;
        _deleteWorkspace = deleteWorkspace;
        _deleteAutomation = deleteAutomation;
        _getAutomation = getAutomation;
    }

    public async Task<ErrorOr<AutomationResponse>> ExecuteAsync(CreateFromAssistantRequest request, CancellationToken cancellationToken = default)
    {
        var content = Encoding.UTF8.GetBytes(request.FileContent ?? string.Empty);

        // Os caminhos são validados de novo: entre a revisão e a confirmação a pasta pode ter sumido (RN-I04).
        var facts = new Dictionary<string, PathFactsResponse>(StringComparer.OrdinalIgnoreCase);
        foreach (var requested in request.Paths ?? [])
        {
            var inspected = await _paths.InspectAsync(requested.Key.Trim(), requested.Path, null, cancellationToken);
            if (inspected.IsError)
                return AssistantErrors.PathNotUsable(requested.Key, inspected.FirstError.Description);
            facts[requested.Key.Trim()] = inspected.Value;
        }

        // Edição (RN-I10): aplica por cima da automação existente; os espaços que ela já usa continuam valendo.
        EditTarget? target = null;
        if (request.AutomationId is { } automationId)
        {
            var loaded = await _edit.LoadAsync(automationId, cancellationToken);
            if (loaded.IsError)
                return loaded.Errors;
            target = loaded.Value;

            var wrongTarget = AssistantEditRules.Check(content, target.Name);
            if (wrongTarget is not null)
                return Error.Validation("Assistant.ProposalRefused", wrongTarget);
        }

        var emails = await AssistantEmailCatalog.LoadAsync(_unitOfWork, cancellationToken);
        var informedPaths = facts.Values.Select(f => f.Path).Concat(target?.Workspaces.Values.Select(w => w.Path) ?? []).ToList();
        var problems = ProposalGuard.Check(content, request.OpensPullRequests, informedPaths, emails);
        if (problems.Count > 0)
            return Error.Validation("Assistant.ProposalRefused", string.Join(" ", problems));

        var analysis = await _analyze.ExecuteAsync(content, cancellationToken);
        if (analysis.IsError)
            return analysis.Errors;

        foreach (var key in analysis.Value.Automations.SelectMany(a => a.Pendencies)
                     .Where(p => p.Kind == PendencyKind.Workspace).Select(p => p.Key).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!facts.ContainsKey(key) && target?.Workspaces.ContainsKey(key) != true)
                return AssistantErrors.PathRequired(key);
        }

        var decisions = new List<ImportDecision>();
        var newName = string.IsNullOrWhiteSpace(request.NewName) ? null : request.NewName.Trim();
        foreach (var automation in analysis.Value.Automations.Where(a => a.Conflict is not null))
        {
            if (target is not null)
            {
                decisions.Add(new ImportDecision(ImportItemKind.Automation, automation.Name, ImportAction.Replace));
                continue;
            }

            if (newName is null)
                return AssistantErrors.NameInUse($"{automation.Name} (2)");
            decisions.Add(new ImportDecision(ImportItemKind.Automation, automation.Name, ImportAction.Copy, newName));
            newName = $"{newName} (2)";
        }

        // Perfis e quadros com o mesmo nome são reaproveitados; o assistente nunca sobrescreve nada que já existe.
        foreach (var profile in analysis.Value.ModelProfiles.Where(p => p.Conflict is not null))
            decisions.Add(new ImportDecision(ImportItemKind.ModelProfile, profile.Name, ImportAction.UseExisting));
        foreach (var board in analysis.Value.Boards.Where(b => b.Conflict is not null))
            decisions.Add(new ImportDecision(ImportItemKind.Board, board.Name, ImportAction.UseExisting));

        var imported = await _confirm.ExecuteAsync(content, request.AnalysisHash, decisions, cancellationToken);
        if (imported.IsError)
            return imported.Errors;

        var createdAutomations = imported.Value.CreatedAutomations.Select(a => a.Id).ToList();
        var touchedAutomations = target is null ? createdAutomations : imported.Value.ReplacedAutomations.Select(a => a.Id).ToList();
        var createdWorkspaces = new List<Guid>();

        var resolved = await ResolvePendenciesAsync(touchedAutomations, facts, target?.Workspaces, createdWorkspaces, cancellationToken);
        if (resolved.IsError)
        {
            // Na edição nada é apagado: a automação já existia e fica em rascunho com a pendência para resolver.
            if (target is null)
                await UndoAsync(createdAutomations, createdWorkspaces);
            return resolved.Errors;
        }

        var main = touchedAutomations.FirstOrDefault();
        return main == Guid.Empty
            ? Error.Failure("Assistant.NothingCreated", "Nenhuma automação foi criada.")
            : await _getAutomation.ExecuteAsync(main, cancellationToken);
    }

    private async Task<ErrorOr<Success>> ResolvePendenciesAsync(
        IReadOnlyList<Guid> automationIds, Dictionary<string, PathFactsResponse> facts, IReadOnlyDictionary<string, EditWorkspace>? existing,
        List<Guid> createdWorkspaces, CancellationToken cancellationToken)
    {
        foreach (var automationId in automationIds)
        {
            var current = await _getAutomation.ExecuteAsync(automationId, cancellationToken);
            if (current.IsError)
                return current.Errors;

            foreach (var pendency in current.Value.Pendencies.Where(p => p.Kind == PendencyKind.Workspace))
            {
                var workspaceId = !facts.TryGetValue(pendency.Key, out var informed) && existing?.TryGetValue(pendency.Key, out var kept) == true
                    ? kept!.Id
                    : await EnsureWorkspaceAsync(informed!, createdWorkspaces, cancellationToken);
                if (workspaceId.IsError)
                    return workspaceId.Errors;

                var done = await _resolvePendency.ExecuteAsync(automationId, pendency.Id, new ResolvePendencyRequest(workspaceId.Value), cancellationToken);
                if (done.IsError)
                    return done.Errors;
            }
        }

        return Result.Success;
    }

    private async Task<ErrorOr<Guid>> EnsureWorkspaceAsync(PathFactsResponse facts, List<Guid> createdWorkspaces, CancellationToken cancellationToken)
    {
        var existing = await _unitOfWork.WorkspaceRepository.GetByPathAsync(facts.Path, cancellationToken);
        if (existing is not null)
            return existing.Id;

        // O nome do espaço é a chave; se já estiver em uso por outra pasta, ganha um número.
        var name = facts.Key;
        for (var suffix = 2; await _unitOfWork.WorkspaceRepository.ExistsByNameAsync(name, null, cancellationToken) && suffix < 20; suffix++)
            name = $"{facts.Key} ({suffix})";

        var created = await _createWorkspace.ExecuteAsync(
            new CreateWorkspaceRequest(
                name, facts.Path, "Criado pelo assistente de automações",
                facts.Kind == WorkspaceKind.Repository ? facts.DefaultBranch : null),
            cancellationToken);
        if (created.IsError)
            return created.Errors;

        createdWorkspaces.Add(created.Value.Id);
        return created.Value.Id;
    }

    // Compensação: apaga só o que este pedido criou (a automação sem manter histórico, que ainda não existe).
    private async Task UndoAsync(IReadOnlyList<Guid> automationIds, IReadOnlyList<Guid> workspaceIds)
    {
        foreach (var id in automationIds)
            await _deleteAutomation.ExecuteAsync(id, new DeleteAutomationRequest(true, false));
        foreach (var id in workspaceIds)
            await _deleteWorkspace.ExecuteAsync(id);
    }
}
