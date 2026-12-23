using ExtendFile.Noctua.Application.Modules.Portability.Responses;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;

/// <summary>Um caminho que o Claude pediu: o usuário precisa informar onde fica (RN-I03).</summary>
public record PathNeedResponse(string Key, string Label, WorkspaceKind Expects);

/// <summary>Só fatos sobre um caminho validado; o conteúdo da pasta nunca é lido nem enviado (RN-I04).</summary>
public record PathFactsResponse(
    string Key, string Path, WorkspaceKind Kind, string Name, string? DefaultBranch, IReadOnlyList<string> ProjectFiles);

/// <param name="FileContent">A proposta em JSON (formato de importação); a criação a recebe de volta.</param>
public record ProposalResponse(string FileContent, ImportAnalysisResponse Analysis, bool OpensPullRequests);

/// <param name="Kind"><c>question</c> ou <c>proposal</c>.</param>
/// <param name="TargetAutomationId">A automação que o Claude identificou, pela conversa, como a que a pessoa quer editar (RN-I15).</param>
public record AssistantReplyResponse(
    string Kind,
    string Message,
    IReadOnlyList<string> Suggestions,
    IReadOnlyList<PathNeedResponse> Needs,
    ProposalResponse? Proposal,
    Guid? TargetAutomationId = null);
