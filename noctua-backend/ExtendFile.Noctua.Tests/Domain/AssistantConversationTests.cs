using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Aggregates;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Constants;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Enums;

namespace ExtendFile.Noctua.Tests.Domain;

/// <summary>Conversa gravada do assistente: limites, alvo fixo, estado da proposta e aplicação única (RN-I01, RN-I14 a RN-I19).</summary>
public class AssistantConversationTests
{
    private static readonly DateTime T = new(2026, 12, 23, 10, 0, 0, DateTimeKind.Utc);

    private static AssistantConversation WithProposal(out Guid messageId, Guid? target = null)
    {
        var conversation = AssistantConversation.Create(target, T);
        messageId = conversation.AddExchange("criar relatório", "proposta", "{}", true, T).Value.Id;
        return conversation;
    }

    [Fact]
    public void A_new_conversation_has_a_default_title_and_the_first_message_names_it()
    {
        var conversation = AssistantConversation.Create(null, T);
        Assert.Equal(AssistantConversation.DefaultTitle, conversation.Title);

        conversation.AddExchange("  Toda segunda às 9h, listar os PRs\nabertos há mais de 3 dias no meu repositório e avisar  ", "ok", "{}", false, T);
        Assert.StartsWith("Toda segunda às 9h", conversation.Title);
        Assert.True(conversation.Title.Length <= 60);

        conversation.AddExchange("outra coisa", "ok", "{}", false, T);
        Assert.StartsWith("Toda segunda", conversation.Title); // só a primeira mensagem dá o título
        Assert.Equal([1, 2, 3, 4], conversation.Messages.Select(m => m.Sequence));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Renaming_requires_a_title(string title)
        => Assert.Equal(AssistantConversationErrors.TitleInvalid, AssistantConversation.Create(null, T).Rename(title, T).FirstError);

    [Fact]
    public void The_conversation_refuses_messages_over_the_count_and_size_limits()
    {
        var conversation = AssistantConversation.Create(null, T);
        Assert.Equal(AssistantConversationErrors.TooLong, conversation.AddExchange(new string('a', AssistantConversation.MaxConversationChars + 1), "x", "{}", false, T).FirstError);

        for (var i = 0; i < AssistantConversation.MaxMessages / 2; i++)
            Assert.False(conversation.AddExchange("m", "r", "{}", false, T).IsError);

        Assert.Equal(AssistantConversation.MaxMessages, conversation.Messages.Count);
        Assert.Equal(AssistantConversationErrors.TooLong, conversation.AddExchange("m", "r", "{}", false, T).FirstError);
    }

    [Fact]
    public void The_target_is_chosen_before_the_first_message_and_fixed_afterwards()
    {
        var target = Guid.NewGuid();
        var conversation = AssistantConversation.Create(null, T);
        Assert.False(conversation.ChangeTarget(target, T).IsError);
        Assert.Equal(target, conversation.TargetAutomationId);

        conversation.AddExchange("oi", "olá", "{}", false, T);
        Assert.Equal(AssistantConversationErrors.TargetLocked, conversation.ChangeTarget(Guid.NewGuid(), T).FirstError);
        Assert.False(conversation.ChangeTarget(target, T).IsError); // repetir o mesmo alvo não muda nada
    }

    [Fact]
    public void A_new_proposal_supersedes_the_pending_one_and_discarding_closes_it()
    {
        var conversation = WithProposal(out var first);
        var second = conversation.AddExchange("ajuste", "nova", "{}", true, T).Value.Id;

        Assert.Equal(ProposalState.Superseded, conversation.Find(first)!.ProposalState);
        Assert.Equal(ProposalState.Pending, conversation.Find(second)!.ProposalState);
        Assert.Equal(AssistantConversationErrors.NotPending, conversation.BeginApply(first, T).FirstError);

        Assert.False(conversation.Discard(second, T).IsError);
        Assert.Equal(ProposalState.Discarded, conversation.Find(second)!.ProposalState);
        Assert.Equal(AssistantConversationErrors.NotPending, conversation.BeginApply(second, T).FirstError);
    }

    [Fact]
    public void A_question_is_not_a_proposal_and_cannot_be_applied()
    {
        var conversation = AssistantConversation.Create(null, T);
        var question = conversation.AddExchange("oi", "qual a frequência?", "{}", false, T).Value.Id;

        Assert.Equal(ProposalState.None, conversation.Find(question)!.ProposalState);
        Assert.Equal(AssistantConversationErrors.ProposalNotFound, conversation.BeginApply(question, T).FirstError);
        Assert.Equal(AssistantConversationErrors.ProposalNotFound, conversation.BeginApply(Guid.NewGuid(), T).FirstError);
    }

    [Fact]
    public void An_applied_proposal_never_becomes_pending_again()
    {
        var conversation = WithProposal(out var id);
        var automation = Guid.NewGuid();

        Assert.False(conversation.BeginApply(id, T).IsError);
        Assert.Equal(AssistantConversationErrors.BeingApplied, conversation.BeginApply(id, T.AddSeconds(30)).FirstError);

        conversation.CompleteApply(id, automation, T.AddSeconds(5));
        var message = conversation.Find(id)!;
        Assert.Equal(ProposalState.Applied, message.ProposalState);
        Assert.Equal(automation, message.AppliedAutomationId);
        Assert.Equal(T.AddSeconds(5), message.AppliedAtUtc);

        Assert.Equal(AssistantConversationErrors.AlreadyApplied, conversation.BeginApply(id, T.AddHours(1)).FirstError);
        Assert.Equal(AssistantConversationErrors.AlreadyApplied, conversation.Discard(id, T).FirstError);
        conversation.AbortApply(id, T);
        Assert.Equal(ProposalState.Applied, message.ProposalState);

        // Uma proposta nova não mexe na aplicada.
        conversation.AddExchange("mais", "outra", "{}", true, T);
        Assert.Equal(ProposalState.Applied, message.ProposalState);
    }

    [Fact]
    public void A_failed_application_releases_the_proposal_and_an_abandoned_claim_can_be_taken_again()
    {
        var conversation = WithProposal(out var id);

        conversation.BeginApply(id, T);
        conversation.AbortApply(id, T);
        Assert.Equal(ProposalState.Pending, conversation.Find(id)!.ProposalState);

        conversation.BeginApply(id, T);
        Assert.True(conversation.BeginApply(id, T.Add(AssistantConversation.ApplyingTimeout).AddSeconds(1)).IsError == false);
    }

    [Fact]
    public void Applying_a_creation_makes_the_created_automation_the_target_and_an_edit_keeps_it()
    {
        var created = Guid.NewGuid();
        var creation = WithProposal(out var creationMessage);
        creation.BeginApply(creationMessage, T);
        creation.CompleteApply(creationMessage, created, T);
        Assert.Equal(created, creation.TargetAutomationId);

        var existing = Guid.NewGuid();
        var edit = WithProposal(out var editMessage, existing);
        edit.BeginApply(editMessage, T);
        edit.CompleteApply(editMessage, existing, T);
        Assert.Equal(existing, edit.TargetAutomationId);
    }

    [Fact]
    public void An_inferred_target_is_set_once_and_supersedes_the_proposals_made_without_it()
    {
        var conversation = WithProposal(out var pending);
        var target = Guid.NewGuid();

        Assert.False(conversation.AssignInferredTarget(target, T).IsError);

        Assert.Equal(target, conversation.TargetAutomationId);
        Assert.Equal(ProposalState.Superseded, conversation.Find(pending)!.ProposalState);
        Assert.False(conversation.AssignInferredTarget(target, T).IsError); // o mesmo alvo não muda nada
        Assert.Equal(AssistantConversationErrors.TargetLocked, conversation.AssignInferredTarget(Guid.NewGuid(), T).FirstError);
        Assert.Equal(target, conversation.TargetAutomationId);
    }

    [Fact]
    public void An_inferred_target_keeps_applied_proposals_as_they_are()
    {
        var conversation = WithProposal(out var applied);
        conversation.BeginApply(applied, T);
        conversation.CompleteApply(applied, Guid.NewGuid(), T);

        // Alvo já definido pela criação: um alvo diferente é recusado e o desfecho da proposta fica.
        Assert.True(conversation.AssignInferredTarget(Guid.NewGuid(), T).IsError);
        Assert.Equal(ProposalState.Applied, conversation.Find(applied)!.ProposalState);
    }
}
