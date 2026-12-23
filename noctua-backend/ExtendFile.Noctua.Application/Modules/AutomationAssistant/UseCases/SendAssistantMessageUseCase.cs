using System.Text;
using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Constants;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;
using ExtendFile.Noctua.Application.Modules.Portability.UseCases.AnalyzeImport;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Automation;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.ModelProfile.Services;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.UseCases;

/// <summary>
/// Um turno da conversa com o assistente (RN-I01 a RN-I07). Sem estado no servidor: o histórico vem na requisição. O Claude
/// roda sem ferramentas, sem MCP e numa pasta temporária vazia; a resposta é validada e, se for proposta, passa pela
/// guarda de privilégio mínimo e pela análise de importação. O que falha volta ao Claude para corrigir.
/// </summary>
public class SendAssistantMessageUseCase : IUseCase
{
    // Todas as ferramentas conhecidas ficam negadas: a conversa só gera texto.
    private static readonly string[] DeniedTools =
        ["Bash", "Read", "Write", "Edit", "MultiEdit", "NotebookEdit", "Glob", "Grep", "LS", "WebSearch", "WebFetch", "Task", "TodoWrite"];

    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromMinutes(3);

    // Quantas automações existentes o Claude vê para decidir se o pedido é uma edição (RN-I15).
    private const int MaxExisting = 100;

    private readonly IClaudeCodeRunner _claude;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IRunScratch _scratch;
    private readonly AssistantPathService _paths;
    private readonly AnalyzeImportUseCase _analyze;
    private readonly AssistantEditService _edit;

    public SendAssistantMessageUseCase(
        IClaudeCodeRunner claude, IUnitOfWork unitOfWork, IRunScratch scratch, AssistantPathService paths, AnalyzeImportUseCase analyze,
        AssistantEditService edit)
    {
        _edit = edit;
        _claude = claude;
        _unitOfWork = unitOfWork;
        _scratch = scratch;
        _paths = paths;
        _analyze = analyze;
    }

    public async Task<ErrorOr<AssistantReplyResponse>> ExecuteAsync(SendAssistantMessageRequest request, CancellationToken cancellationToken = default)
    {
        var messages = request.Messages ?? [];
        if (messages.Count == 0 || messages.All(m => string.IsNullOrWhiteSpace(m.Content)))
            return AssistantErrors.EmptyMessage;
        if (messages[^1].Role != AssistantRole.User)
            return AssistantErrors.LastMessageNotUser;
        if (messages.Count > AssistantErrors.MaxMessages || messages.Sum(m => m.Content?.Length ?? 0) > AssistantErrors.MaxConversationChars)
            return AssistantErrors.ConversationTooLong;

        var status = await _claude.GetStatusAsync(cancellationToken);
        if (status.IsError)
            return AssistantErrors.ClaudeUnavailable(status.FirstError.Description);
        if (!status.Value.Ready)
            return AssistantErrors.ClaudeUnavailable(status.Value.Message);

        // Edição (RN-I10): a automação atual vai ao Claude e os espaços que ela já usa valem sem informar de novo.
        EditTarget? target = null;
        if (request.AutomationId is { } automationId)
        {
            var loaded = await _edit.LoadAsync(automationId, cancellationToken);
            if (loaded.IsError)
                return loaded.Errors;
            target = loaded.Value;
        }

        // Sem alvo, o Claude decide pelo que existe se é criação ou edição de uma automação (RN-I15).
        var infer = target is null && request.InferTarget;
        var existing = infer ? await LoadExistingAsync(cancellationToken) : null;
        Guid? inferredId = null;

        var paths = await _paths.InspectAllAsync(request.Paths, cancellationToken);
        var informed = new List<string>();
        var informedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void RefreshInformed()
        {
            informed = paths.Where(p => p.Facts is not null).Select(p => p.Facts!.Path)
                .Concat(target?.Workspaces.Values.Select(w => w.Path) ?? []).ToList();
            informedKeys = paths.Where(p => p.Facts is not null).Select(p => p.Key)
                .Concat(target?.Workspaces.Keys ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        RefreshInformed();
        var model = await ResolveModelAsync(cancellationToken);
        var emails = await AssistantEmailCatalog.LoadAsync(_unitOfWork, cancellationToken);

        string? correction = null;
        for (var attempt = 0; attempt <= AssistantErrors.MaxCorrections; attempt++)
        {
            var inferring = infer && target is null;
            var instruction = AssistantInstructionBuilder.Build(
                messages, paths, correction, emails, target?.CurrentFile, inferring ? existing : null);
            var answer = await AskClaudeAsync(instruction, model, target is not null, inferring, cancellationToken);
            if (answer.IsError)
                return answer.Errors;

            var parsed = AssistantReplyParser.Parse(answer.Value);
            if (parsed.Reply is null)
            {
                correction = parsed.Problem;
                continue;
            }

            var reply = parsed.Reply;

            if (inferring && reply.Target is not null)
            {
                var found = await _unitOfWork.AutomationRepository.GetByNameAsync(reply.Target, cancellationToken);
                if (found is null)
                {
                    correction = $"O \"target\" \"{reply.Target}\" não está em <automacoes_existentes>. Use o nome EXATO da lista, "
                        + "ou omita \"target\" se a pessoa quer criar uma automação nova.";
                    continue;
                }

                inferredId = found.Id;
                if (reply.Kind == AssistantReplyParser.Proposal)
                {
                    // A proposta nasceu sem ver a automação: o turno é refeito com ela, sem gastar uma das correções.
                    var loaded = await _edit.LoadAsync(found.Id, cancellationToken);
                    if (loaded.IsError)
                        return loaded.Errors;

                    target = loaded.Value;
                    RefreshInformed();
                    correction = null;
                    attempt--;
                    continue;
                }
            }

            if (reply.Kind == AssistantReplyParser.Question)
                return new AssistantReplyResponse(reply.Kind, reply.Message, reply.Suggestions, reply.Needs, null, inferredId);

            var problems = ProposalGuard.Check(reply.FileContent!, reply.OpensPullRequests, informed, emails);
            if (problems.Count > 0)
            {
                correction = "A proposta foi recusada pelo Noctua. Corrija e envie de novo:\n- " + string.Join("\n- ", problems);
                continue;
            }

            if (target is not null)
            {
                var wrongTarget = AssistantEditRules.Check(reply.FileContent!, target.Name);
                if (wrongTarget is not null)
                {
                    correction = wrongTarget;
                    continue;
                }
            }

            var analysis = await _analyze.ExecuteAsync(reply.FileContent!, cancellationToken);
            if (analysis.IsError)
            {
                correction = "A proposta é inválida. Corrija e envie de novo:\n- "
                    + string.Join("\n- ", analysis.Errors.Select(e => $"{e.Code}: {e.Description}"));
                continue;
            }

            // Pendências de pasta ou repositório só valem com caminho validado: o que falta vira pedido, não palpite.
            var missing = analysis.Value.Automations
                .SelectMany(a => a.Pendencies)
                .Where(p => p.Kind == Domain.Modules.Automation.Enums.PendencyKind.Workspace && !informedKeys.Contains(p.Key))
                .Select(p => p.Key)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (missing.Count > 0)
            {
                correction = $"A proposta usa os espaços de trabalho {string.Join(", ", missing)} sem caminho validado. "
                    + "Responda com kind \"question\" e \"needs\" pedindo esses caminhos à pessoa; não crie a proposta ainda.";
                continue;
            }

            return new AssistantReplyResponse(
                reply.Kind, reply.Message, reply.Suggestions, reply.Needs,
                new ProposalResponse(Encoding.UTF8.GetString(reply.FileContent!), analysis.Value, reply.OpensPullRequests),
                inferredId);
        }

        return AssistantErrors.NoUsableReply;
    }

    private async Task<string?> ResolveModelAsync(CancellationToken cancellationToken)
    {
        var settings = await _unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        var profile = settings.DefaultModelProfileId is { } id
            ? await _unitOfWork.ModelProfileRepository.GetByIdAsync(id, cancellationToken)
            : null;

        var resolved = ModelProfileResolver.Resolve(null, null, profile);
        return resolved.IsError ? null : resolved.Value.Model;
    }

    private async Task<IReadOnlyList<ExistingAutomation>> LoadExistingAsync(CancellationToken cancellationToken)
    {
        var page = await _unitOfWork.AutomationRepository.ListAsync(
            new AutomationFilter(), new PaginationParams { Page = 1, PageSize = MaxExisting }, cancellationToken);
        return page.Items.Select(a => new ExistingAutomation(a.Name, a.Description)).ToList();
    }

    private async Task<ErrorOr<string>> AskClaudeAsync(string instruction, string? model, bool editing, bool inferTarget, CancellationToken cancellationToken)
    {
        var runId = Guid.NewGuid();
        var folder = _scratch.EnsureWorkFolder(runId);
        try
        {
            var invocation = new ClaudeInvocation
            {
                WorkingDirectory = folder,
                Instruction = instruction,
                Timeout = ReplyTimeout,
                Model = model,
                MaxTurns = 1,
                AllowedTools = [],
                DisallowedTools = DeniedTools,
                AllowedMcpServers = [],
                AppendSystemPrompt = AssistantPrompt.Build(editing, inferTarget),
                RunId = runId
            };

            string? text = null;
            var isError = false;
            ClaudeFailure? failure = null;

            await foreach (var claudeEvent in _claude.RunAsync(invocation, cancellationToken))
            {
                switch (claudeEvent)
                {
                    case ClaudeResult result:
                        text = result.Text;
                        isError = result.IsError;
                        break;
                    case ClaudeError error:
                        failure = error.Failure;
                        break;
                }
            }

            if (failure is not null)
                return AssistantErrors.ClaudeFailed(failure.Message);
            if (text is null || isError)
                return AssistantErrors.ClaudeFailed(string.IsNullOrWhiteSpace(text) ? "O Claude não devolveu resposta." : text);

            return text;
        }
        finally
        {
            _scratch.Cleanup(runId);
        }
    }
}
