using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;

/// <param name="AutomationId">A automação que a conversa edita; vazio, a conversa cria uma nova (RN-I15).</param>
public record CreateConversationRequest(Guid? AutomationId = null);

public record RenameConversationRequest(string Title);

/// <param name="Content">A mensagem nova; o histórico vem da conversa gravada (RN-I01, RN-I14).</param>
/// <param name="Paths">Caminhos novos informados nesta mensagem; somam-se aos já gravados na conversa.</param>
public record SendConversationMessageRequest(string Content, IReadOnlyList<AssistantPathRequest>? Paths = null);

public record ValidateConversationPathRequest(string Key, string Path, WorkspaceKind? Expects = null);

/// <param name="NewName">Nome novo quando o da proposta já existe (cria cópia; nunca substitui). Ignorado na edição.</param>
public record ApplyProposalRequest(string? NewName = null);
