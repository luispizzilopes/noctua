using ExtendFile.Noctua.BuildingBlocks.Common.Class.Base;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Enums;

namespace ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Entities;

/// <summary>Uma mensagem da conversa. A resposta tipada do Claude (pergunta ou proposta) fica em <see cref="ReplyJson"/>.</summary>
public class AssistantMessage : Entity<Guid>
{
    public Guid ConversationId { get; private set; }
    public int Sequence { get; private set; }
    public AssistantMessageRole Role { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public string? ReplyJson { get; private set; }
    public ProposalState ProposalState { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? ApplyingAtUtc { get; private set; }
    public DateTime? AppliedAtUtc { get; private set; }
    public Guid? AppliedAutomationId { get; private set; }

    private AssistantMessage() { }

    internal static AssistantMessage Create(
        Guid conversationId, int sequence, AssistantMessageRole role, string content, string? replyJson, bool hasProposal, DateTime nowUtc)
        => new()
        {
            Id = Guid.NewGuid(),
            ConversationId = conversationId,
            Sequence = sequence,
            Role = role,
            Content = content,
            ReplyJson = replyJson,
            ProposalState = hasProposal ? ProposalState.Pending : ProposalState.None,
            CreatedAtUtc = nowUtc
        };

    internal void Supersede() => ProposalState = ProposalState.Superseded;
    internal void Discard() => ProposalState = ProposalState.Discarded;

    internal void BeginApply(DateTime nowUtc)
    {
        ProposalState = ProposalState.Applying;
        ApplyingAtUtc = nowUtc;
    }

    internal void CompleteApply(Guid automationId, DateTime nowUtc)
    {
        ProposalState = ProposalState.Applied;
        AppliedAtUtc = nowUtc;
        AppliedAutomationId = automationId;
    }

    internal void AbortApply()
    {
        ProposalState = ProposalState.Pending;
        ApplyingAtUtc = null;
    }
}
