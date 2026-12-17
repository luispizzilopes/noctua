using ErrorOr;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Constants;

public static class AssistantErrors
{
    // 502: o Claude respondeu, mas não de um jeito utilizável (ErrorType 502 é mapeado na camada de apresentação).
    public const ErrorType BadGateway = (ErrorType)502;

    public const int MaxMessages = 24;
    public const int MaxConversationChars = 20_000;
    public const int MaxCorrections = 2;
    public const int MaxSteps = 15;

    public static readonly Error ConversationTooLong = Error.Validation(
        "Assistant.ConversationTooLong", "A conversa ficou longa demais. Comece uma nova conversa com o que já foi decidido.");

    public static readonly Error LastMessageNotUser = Error.Validation(
        "Assistant.LastMessageNotUser", "A última mensagem da conversa precisa ser do usuário.");

    public static readonly Error EmptyMessage = Error.Validation("Assistant.EmptyMessage", "Escreva a mensagem antes de enviar.");

    public static Error ClaudeUnavailable(string? detail) => Error.Conflict(
        "Assistant.ClaudeUnavailable",
        string.IsNullOrWhiteSpace(detail)
            ? "O Claude Code não está pronto. Verifique a instalação e o acesso em Configurações."
            : $"O Claude Code não está pronto: {detail}");

    public static readonly Error NoUsableReply = Error.Custom(
        (int)BadGateway, "Assistant.NoUsableReply",
        "Não foi possível montar a automação agora. Tente reformular o pedido ou começar uma nova conversa.");

    public static Error ClaudeFailed(string message) => Error.Custom((int)BadGateway, "Assistant.ClaudeFailed", message);

    public static Error PathRequired(string key) => Error.Validation(
        "Assistant.PathRequired", $"Informe o caminho de \"{key}\" para criar a automação.");

    public static Error NameInUse(string suggested) => Error.Conflict(
        "Assistant.NameInUse", $"Já existe uma automação com esse nome. Sugestão: \"{suggested}\".");

    public static Error PathNotUsable(string key, string reason) => Error.Validation(
        "Assistant.PathNotUsable", $"O caminho de \"{key}\" não pode ser usado: {reason}");
}
