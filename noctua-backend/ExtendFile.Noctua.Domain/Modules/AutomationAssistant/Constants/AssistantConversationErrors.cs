using ErrorOr;

namespace ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Constants;

public static class AssistantConversationErrors
{
    public static readonly Error NotFound = Error.NotFound("AssistantConversation.NotFound", "Conversa não encontrada.");

    public static readonly Error TitleInvalid = Error.Validation(
        "AssistantConversation.Title", "O título é obrigatório e deve ter no máximo 120 caracteres.");

    public static readonly Error TooLong = Error.Validation(
        "Assistant.ConversationTooLong", "A conversa ficou longa demais. Comece uma nova conversa com o que já foi decidido.");

    public static readonly Error ProposalNotFound = Error.NotFound(
        "AssistantConversation.ProposalNotFound", "Proposta não encontrada nessa conversa.");

    public static readonly Error AlreadyApplied = Error.Conflict(
        "AssistantConversation.AlreadyApplied", "Essa proposta já foi aplicada e não pode ser aplicada de novo. Peça uma nova proposta na conversa.");

    public static readonly Error BeingApplied = Error.Conflict(
        "AssistantConversation.BeingApplied", "Essa proposta está sendo aplicada agora. Aguarde um instante.");

    public static readonly Error NotPending = Error.Conflict(
        "AssistantConversation.NotPending", "Essa proposta foi descartada ou substituída por outra mais recente.");

    public static readonly Error TargetLocked = Error.Conflict(
        "AssistantConversation.TargetLocked", "O alvo da conversa não pode mudar depois da primeira mensagem. Comece uma nova conversa.");

    public static readonly Error TargetMissing = Error.Conflict(
        "AssistantConversation.TargetMissing", "A automação dessa conversa não existe mais. Comece uma nova conversa.");
}
