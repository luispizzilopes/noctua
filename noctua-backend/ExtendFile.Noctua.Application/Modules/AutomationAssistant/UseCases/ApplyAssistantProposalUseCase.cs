using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;
using ExtendFile.Noctua.Domain.Exceptions;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Constants;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.UseCases;

/// <summary>
/// Aplica uma proposta gravada numa conversa, no máximo uma vez (RN-I17). Primeiro reivindica a proposta (gravação com trava de
/// versão: de duas confirmações simultâneas só uma passa), depois cria ou edita a automação e marca a proposta como aplicada.
/// Se a aplicação falha, a reivindicação é desfeita e a proposta continua pendente. O conteúdo vem da proposta gravada, nunca
/// do cliente.
/// </summary>
public class ApplyAssistantProposalUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly CreateFromAssistantUseCase _create;

    public ApplyAssistantProposalUseCase(IUnitOfWork unitOfWork, IClock clock, CreateFromAssistantUseCase create)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _create = create;
    }

    public async Task<ErrorOr<AutomationResponse>> ExecuteAsync(
        Guid conversationId, Guid messageId, ApplyProposalRequest request, CancellationToken cancellationToken = default)
    {
        var conversation = await _unitOfWork.AssistantConversationRepository.GetByIdAsync(conversationId, cancellationToken);
        if (conversation is null)
            return AssistantConversationErrors.NotFound;

        var message = conversation.Find(messageId);
        var proposal = AssistantReplyJson.Deserialize(message?.ReplyJson)?.Proposal;
        if (message is null || proposal is null)
            return AssistantConversationErrors.ProposalNotFound;

        var targetId = conversation.TargetAutomationId;
        if (targetId is { } id && await _unitOfWork.AutomationRepository.GetByIdAsync(id, cancellationToken) is null)
            return AssistantConversationErrors.TargetMissing;

        var claimed = conversation.BeginApply(messageId, _clock.UtcNow);
        if (claimed.IsError)
            return claimed.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);

        ErrorOr<AutomationResponse> applied;
        try
        {
            applied = await _create.ExecuteAsync(
                new CreateFromAssistantRequest(
                    proposal.FileContent, proposal.Analysis.AnalysisHash, ConversationPaths.Read(conversation),
                    proposal.OpensPullRequests, request.NewName, targetId),
                cancellationToken);
        }
        catch (Exception)
        {
            await ReleaseAsync(conversationId, messageId, cancellationToken);
            throw;
        }

        if (applied.IsError)
        {
            await ReleaseAsync(conversationId, messageId, cancellationToken);
            return applied.Errors;
        }

        await CompleteAsync(conversationId, messageId, applied.Value.Id, cancellationToken);
        return applied;
    }

    // A criação pode ter limpado o rastreamento (conflito de concorrência): a conversa é lida de novo antes de gravar o desfecho.
    private async Task ReleaseAsync(Guid conversationId, Guid messageId, CancellationToken cancellationToken)
    {
        var conversation = await _unitOfWork.AssistantConversationRepository.GetByIdAsync(conversationId, cancellationToken);
        if (conversation is null)
            return;

        conversation.AbortApply(messageId, _clock.UtcNow);
        await _unitOfWork.CommitAsync(cancellationToken);
    }

    private async Task CompleteAsync(Guid conversationId, Guid messageId, Guid automationId, CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            var conversation = await _unitOfWork.AssistantConversationRepository.GetByIdAsync(conversationId, cancellationToken);
            if (conversation is null)
                return;

            conversation.CompleteApply(messageId, automationId, _clock.UtcNow);
            try
            {
                await _unitOfWork.CommitAsync(cancellationToken);
                return;
            }
            catch (ConcurrencyConflictException) when (attempt < 2)
            {
            }
        }
    }
}
