using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;

public enum AssistantRole
{
    User = 1,
    Assistant = 2
}

public record AssistantMessageRequest(AssistantRole Role, string Content);

/// <summary>Um caminho que o usuário informou para uma chave pedida pelo Claude (ex.: "archdraw-backend").</summary>
public record AssistantPathRequest(string Key, string Path);

/// <param name="Messages">O histórico inteiro da conversa; a última mensagem é do usuário (RN-I01).</param>
/// <param name="Paths">Os caminhos já informados; são validados de novo a cada resposta (RN-I04).</param>
/// <param name="AutomationId">Quando informado, a conversa edita essa automação em vez de criar uma nova (RN-I10).</param>
/// <param name="InferTarget">Sem <paramref name="AutomationId"/>, o Claude vê as automações existentes e decide se é criação ou edição de uma delas (RN-I15).</param>
public record SendAssistantMessageRequest(
    IReadOnlyList<AssistantMessageRequest> Messages, IReadOnlyList<AssistantPathRequest>? Paths = null, Guid? AutomationId = null,
    bool InferTarget = false);

public record ValidateAssistantPathRequest(string Key, string Path, WorkspaceKind? Expects = null);

/// <param name="FileContent">A proposta, no formato de importação, exatamente como foi analisada.</param>
/// <param name="OpensPullRequests">O que a proposta declarou sobre abrir PR; a revisão mostra isso ao usuário.</param>
/// <param name="NewName">Nome novo quando o da proposta já existe (cria cópia; nunca substitui). Ignorado na edição.</param>
/// <param name="AutomationId">Automação que a proposta edita: aplica por cima dela, mantendo o histórico (RN-I10).</param>
public record CreateFromAssistantRequest(
    string FileContent,
    string AnalysisHash,
    IReadOnlyList<AssistantPathRequest> Paths,
    bool OpensPullRequests = false,
    string? NewName = null,
    Guid? AutomationId = null);
