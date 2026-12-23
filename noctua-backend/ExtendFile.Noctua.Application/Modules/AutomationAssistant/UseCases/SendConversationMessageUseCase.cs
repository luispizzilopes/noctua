using ErrorOr;
using ExtendFile.Noctua.Application.Interfaces.UseCases;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Constants;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Constants;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Enums;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.UseCases;

/// <summary>
/// Um turno da conversa gravada (RN-I01, RN-I14, RN-I15): monta o histórico a partir da conversa, chama o assistente com o alvo
/// dela e grava a mensagem do usuário e a resposta juntas. Nada é gravado se a resposta falhar ou for cancelada.
/// </summary>
public class SendConversationMessageUseCase : IUseCase
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly SendAssistantMessageUseCase _assistant;
    private readonly AssistantPathService _paths;

    public SendConversationMessageUseCase(IUnitOfWork unitOfWork, IClock clock, SendAssistantMessageUseCase assistant, AssistantPathService paths)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _assistant = assistant;
        _paths = paths;
    }

    public async Task<ErrorOr<ConversationExchangeResponse>> ExecuteAsync(
        Guid conversationId, SendConversationMessageRequest request, CancellationToken cancellationToken = default)
    {
        var conversation = await _unitOfWork.AssistantConversationRepository.GetByIdAsync(conversationId, cancellationToken);
        if (conversation is null)
            return AssistantConversationErrors.NotFound;

        var content = request.Content?.Trim() ?? string.Empty;
        if (content.Length == 0)
            return AssistantErrors.EmptyMessage;

        var allowed = conversation.CheckCanSend(content);
        if (allowed.IsError)
            return allowed.Errors;

        if (conversation.TargetAutomationId is { } targetId
            && await _unitOfWork.AutomationRepository.GetByIdAsync(targetId, cancellationToken) is null)
            return AssistantConversationErrors.TargetMissing;

        var history = conversation.Messages.OrderBy(m => m.Sequence)
            .Select(m => new AssistantMessageRequest(m.Role == AssistantMessageRole.User ? AssistantRole.User : AssistantRole.Assistant, m.Content))
            .Append(new AssistantMessageRequest(AssistantRole.User, content))
            .ToList();
        var paths = ConversationPaths.Merge(ConversationPaths.Read(conversation), request.Paths);

        var reply = await _assistant.ExecuteAsync(
            new SendAssistantMessageRequest(history, paths, conversation.TargetAutomationId, InferTarget: true), cancellationToken);
        if (reply.IsError)
            return reply.Errors;

        // O Claude identificou a automação pela conversa (RN-I15): vira o alvo e as propostas de antes, feitas sem ele, ficam substituídas
        // (por isso vem antes de gravar a troca: a proposta desta resposta já foi feita com o alvo).
        if (conversation.TargetAutomationId is null && reply.Value.TargetAutomationId is { } inferred)
        {
            var assigned = conversation.AssignInferredTarget(inferred, _clock.UtcNow);
            if (assigned.IsError)
                return assigned.Errors;
        }

        var added = conversation.AddExchange(
            content, reply.Value.Message, AssistantReplyJson.Serialize(reply.Value), reply.Value.Proposal is not null, _clock.UtcNow);
        if (added.IsError)
            return added.Errors;

        conversation.SetPaths(ConversationPaths.Write(paths), _clock.UtcNow);
        await _unitOfWork.CommitAsync(cancellationToken);

        var stored = conversation.Messages;
        var targetName = conversation.TargetAutomationId is { } currentTarget
            ? (await _unitOfWork.AutomationRepository.GetByIdAsync(currentTarget, cancellationToken))?.Name
            : null;
        var valid = (await _paths.InspectAllAsync(paths, cancellationToken)).Where(p => p.Facts is not null).Select(p => p.Facts!).ToList();
        return new ConversationExchangeResponse(
            conversation.Title,
            AssistantReplyJson.ToResponse(stored[^2]),
            AssistantReplyJson.ToResponse(stored[^1]),
            valid,
            conversation.CheckCanSend(string.Empty).IsError,
            conversation.TargetAutomationId,
            targetName);
    }
}
