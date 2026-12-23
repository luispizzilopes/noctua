using System.Text.Json;
using System.Text.Json.Serialization;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Aggregates;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Entities;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Enums;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;

/// <param name="TargetAutomationName">Nome da automação-alvo; vazio quando a conversa é de criação ou o alvo foi excluído.</param>
public record ConversationSummaryResponse(
    Guid Id, string Title, Guid? TargetAutomationId, string? TargetAutomationName, bool TargetMissing, DateTime CreatedAtUtc, DateTime UpdatedAtUtc);

/// <param name="Reply">Na mensagem do Claude: a resposta tipada (pergunta ou proposta).</param>
/// <param name="ProposalState">Só nas mensagens com proposta; nas outras, <c>None</c>.</param>
public record ConversationMessageResponse(
    Guid Id, AssistantMessageRole Role, string Content, AssistantReplyResponse? Reply, ProposalState ProposalState,
    DateTime CreatedAtUtc, DateTime? AppliedAtUtc, Guid? AppliedAutomationId);

/// <param name="Paths">Os caminhos gravados que ainda são válidos; os que deixaram de servir não aparecem.</param>
/// <param name="LimitReached">Não cabe mais mensagem: o usuário precisa começar uma nova conversa (RN-I01).</param>
public record ConversationResponse(
    Guid Id, string Title, Guid? TargetAutomationId, string? TargetAutomationName, bool TargetMissing, DateTime CreatedAtUtc, DateTime UpdatedAtUtc,
    IReadOnlyList<PathFactsResponse> Paths, IReadOnlyList<ConversationMessageResponse> Messages, bool LimitReached);

/// <summary>O que o envio de uma mensagem gravou: as duas mensagens novas, o título e o alvo atual (que o Claude pode ter acabado de deduzir, RN-I15).</summary>
public record ConversationExchangeResponse(
    string Title, ConversationMessageResponse User, ConversationMessageResponse Assistant, IReadOnlyList<PathFactsResponse> Paths, bool LimitReached,
    Guid? TargetAutomationId, string? TargetAutomationName);

/// <summary>Como a resposta tipada do Claude é guardada na mensagem e lida de volta.</summary>
public static class AssistantReplyJson
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Serialize(AssistantReplyResponse reply) => JsonSerializer.Serialize(reply, Options);

    public static AssistantReplyResponse? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;

        try
        {
            return JsonSerializer.Deserialize<AssistantReplyResponse>(json, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static ConversationMessageResponse ToResponse(AssistantMessage message)
        => new(
            message.Id, message.Role, message.Content, Deserialize(message.ReplyJson), message.ProposalState,
            message.CreatedAtUtc, message.AppliedAtUtc, message.AppliedAutomationId);
}

public static class AssistantConversationMapper
{
    public static ConversationSummaryResponse Summary(AssistantConversation c, string? targetName)
        => new(c.Id, c.Title, c.TargetAutomationId, targetName, c.TargetAutomationId is not null && targetName is null, c.CreatedAtUtc, c.UpdatedAtUtc);
}
