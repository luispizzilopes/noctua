using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Automation.Responses;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Requests;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Responses;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;
using ExtendFile.Noctua.Application.Modules.AutomationAssistant.UseCases;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Aggregates;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Constants;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Commands.Conversations;

public record CreateConversationCommand(CreateConversationRequest Request) : IRequest<ErrorOr<ConversationResponse>>;

public record RenameConversationCommand(Guid Id, RenameConversationRequest Request) : IRequest<ErrorOr<ConversationSummaryResponse>>;

public record DeleteConversationCommand(Guid Id) : IRequest<ErrorOr<Deleted>>;

public record SendConversationMessageCommand(Guid Id, SendConversationMessageRequest Request) : IRequest<ErrorOr<ConversationExchangeResponse>>;

public record ValidateConversationPathCommand(Guid Id, ValidateConversationPathRequest Request) : IRequest<ErrorOr<PathFactsResponse>>;

public record RemoveConversationPathCommand(Guid Id, string Key) : IRequest<ErrorOr<Success>>;

public record DiscardProposalCommand(Guid Id, Guid MessageId) : IRequest<ErrorOr<ConversationMessageResponse>>;

public record ApplyProposalCommand(Guid Id, Guid MessageId, ApplyProposalRequest Request) : IRequest<ErrorOr<AutomationResponse>>;

public record ListConversationsQuery(PaginationParams Pagination) : IRequest<ErrorOr<PaginedResult<ConversationSummaryResponse>>>;

public record GetConversationQuery(Guid Id) : IRequest<ErrorOr<ConversationResponse>>;

public class CreateConversationCommandValidator : AbstractValidator<CreateConversationCommand>
{
    public CreateConversationCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().WithMessage("Envie os dados da conversa.");
    }
}

public class RenameConversationCommandValidator : AbstractValidator<RenameConversationCommand>
{
    public RenameConversationCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().WithMessage("Envie o novo título.");
        RuleFor(x => x.Request.Title).NotEmpty().MaximumLength(AssistantConversation.TitleMaxLength)
            .WithMessage($"O título é obrigatório e deve ter no máximo {AssistantConversation.TitleMaxLength} caracteres.")
            .When(x => x.Request is not null);
    }
}

public class SendConversationMessageCommandValidator : AbstractValidator<SendConversationMessageCommand>
{
    public SendConversationMessageCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().WithMessage("Envie a mensagem.");
        RuleFor(x => x.Request.Content).NotEmpty().WithMessage("Escreva a mensagem antes de enviar.").When(x => x.Request is not null);
    }
}

public class ValidateConversationPathCommandValidator : AbstractValidator<ValidateConversationPathCommand>
{
    public ValidateConversationPathCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().WithMessage("Envie o caminho.");
        RuleFor(x => x.Request.Key).NotEmpty().WithMessage("Informe a chave do caminho.").When(x => x.Request is not null);
        RuleFor(x => x.Request.Path).NotEmpty().WithMessage("Informe o caminho.").When(x => x.Request is not null);
    }
}

public class ApplyProposalCommandValidator : AbstractValidator<ApplyProposalCommand>
{
    public ApplyProposalCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().WithMessage("Envie os dados da aplicação.");
    }
}

public class ConversationCommandHandlers :
    IRequestHandler<CreateConversationCommand, ErrorOr<ConversationResponse>>,
    IRequestHandler<RenameConversationCommand, ErrorOr<ConversationSummaryResponse>>,
    IRequestHandler<DeleteConversationCommand, ErrorOr<Deleted>>,
    IRequestHandler<SendConversationMessageCommand, ErrorOr<ConversationExchangeResponse>>,
    IRequestHandler<ValidateConversationPathCommand, ErrorOr<PathFactsResponse>>,
    IRequestHandler<RemoveConversationPathCommand, ErrorOr<Success>>,
    IRequestHandler<DiscardProposalCommand, ErrorOr<ConversationMessageResponse>>,
    IRequestHandler<ApplyProposalCommand, ErrorOr<AutomationResponse>>,
    IRequestHandler<ListConversationsQuery, ErrorOr<PaginedResult<ConversationSummaryResponse>>>,
    IRequestHandler<GetConversationQuery, ErrorOr<ConversationResponse>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly AssistantPathService _paths;
    private readonly SendConversationMessageUseCase _send;
    private readonly ApplyAssistantProposalUseCase _apply;

    public ConversationCommandHandlers(
        IUnitOfWork unitOfWork, IClock clock, AssistantPathService paths, SendConversationMessageUseCase send, ApplyAssistantProposalUseCase apply)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _paths = paths;
        _send = send;
        _apply = apply;
    }

    public async Task<ErrorOr<ConversationResponse>> Handle(CreateConversationCommand command, CancellationToken cancellationToken)
    {
        if (command.Request.AutomationId is { } automationId
            && await _unitOfWork.AutomationRepository.GetByIdAsync(automationId, cancellationToken) is null)
            return AutomationErrors.NotFound;

        var conversation = AssistantConversation.Create(command.Request.AutomationId, _clock.UtcNow);
        await _unitOfWork.AssistantConversationRepository.AddAsync(conversation, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return await ToResponseAsync(conversation, cancellationToken);
    }

    public async Task<ErrorOr<ConversationSummaryResponse>> Handle(RenameConversationCommand command, CancellationToken cancellationToken)
    {
        var conversation = await _unitOfWork.AssistantConversationRepository.GetByIdAsync(command.Id, cancellationToken);
        if (conversation is null)
            return AssistantConversationErrors.NotFound;

        var renamed = conversation.Rename(command.Request.Title, _clock.UtcNow);
        if (renamed.IsError)
            return renamed.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return AssistantConversationMapper.Summary(conversation, await TargetNameAsync(conversation.TargetAutomationId, cancellationToken));
    }

    public async Task<ErrorOr<Deleted>> Handle(DeleteConversationCommand command, CancellationToken cancellationToken)
    {
        var conversation = await _unitOfWork.AssistantConversationRepository.GetByIdAsync(command.Id, cancellationToken);
        if (conversation is null)
            return AssistantConversationErrors.NotFound;

        _unitOfWork.AssistantConversationRepository.Remove(conversation);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Deleted;
    }

    public Task<ErrorOr<ConversationExchangeResponse>> Handle(SendConversationMessageCommand command, CancellationToken cancellationToken)
        => _send.ExecuteAsync(command.Id, command.Request, cancellationToken);

    public async Task<ErrorOr<PathFactsResponse>> Handle(ValidateConversationPathCommand command, CancellationToken cancellationToken)
    {
        var conversation = await _unitOfWork.AssistantConversationRepository.GetByIdAsync(command.Id, cancellationToken);
        if (conversation is null)
            return AssistantConversationErrors.NotFound;

        var facts = await _paths.InspectAsync(command.Request.Key.Trim(), command.Request.Path, command.Request.Expects, cancellationToken);
        if (facts.IsError)
            return facts.Errors;

        var merged = ConversationPaths.Merge(
            ConversationPaths.Read(conversation), [new AssistantPathRequest(facts.Value.Key, command.Request.Path)]);
        conversation.SetPaths(ConversationPaths.Write(merged), _clock.UtcNow);
        await _unitOfWork.CommitAsync(cancellationToken);
        return facts.Value;
    }

    public async Task<ErrorOr<Success>> Handle(RemoveConversationPathCommand command, CancellationToken cancellationToken)
    {
        var conversation = await _unitOfWork.AssistantConversationRepository.GetByIdAsync(command.Id, cancellationToken);
        if (conversation is null)
            return AssistantConversationErrors.NotFound;

        var kept = ConversationPaths.Read(conversation)
            .Where(p => !string.Equals(p.Key, command.Key, StringComparison.OrdinalIgnoreCase)).ToList();
        conversation.SetPaths(ConversationPaths.Write(kept), _clock.UtcNow);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Success;
    }

    public async Task<ErrorOr<ConversationMessageResponse>> Handle(DiscardProposalCommand command, CancellationToken cancellationToken)
    {
        var conversation = await _unitOfWork.AssistantConversationRepository.GetByIdAsync(command.Id, cancellationToken);
        if (conversation is null)
            return AssistantConversationErrors.NotFound;

        var discarded = conversation.Discard(command.MessageId, _clock.UtcNow);
        if (discarded.IsError)
            return discarded.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return AssistantReplyJson.ToResponse(conversation.Find(command.MessageId)!);
    }

    public Task<ErrorOr<AutomationResponse>> Handle(ApplyProposalCommand command, CancellationToken cancellationToken)
        => _apply.ExecuteAsync(command.Id, command.MessageId, command.Request, cancellationToken);

    public async Task<ErrorOr<PaginedResult<ConversationSummaryResponse>>> Handle(ListConversationsQuery query, CancellationToken cancellationToken)
    {
        var page = await _unitOfWork.AssistantConversationRepository.ListAsync(query.Pagination, cancellationToken);
        var names = new Dictionary<Guid, string?>();
        foreach (var id in page.Items.Where(c => c.TargetAutomationId is not null).Select(c => c.TargetAutomationId!.Value).Distinct())
            names[id] = await TargetNameAsync(id, cancellationToken);

        return new PaginedResult<ConversationSummaryResponse>
        {
            Items = page.Items.Select(c => AssistantConversationMapper.Summary(c, c.TargetAutomationId is { } t ? names[t] : null)).ToList(),
            TotalCount = page.TotalCount, Page = page.Page, PageSize = page.PageSize
        };
    }

    public async Task<ErrorOr<ConversationResponse>> Handle(GetConversationQuery query, CancellationToken cancellationToken)
    {
        var conversation = await _unitOfWork.AssistantConversationRepository.GetByIdAsync(query.Id, cancellationToken);
        return conversation is null ? AssistantConversationErrors.NotFound : await ToResponseAsync(conversation, cancellationToken);
    }

    private async Task<string?> TargetNameAsync(Guid? automationId, CancellationToken cancellationToken)
        => automationId is null ? null : (await _unitOfWork.AutomationRepository.GetByIdAsync(automationId.Value, cancellationToken))?.Name;

    private async Task<ConversationResponse> ToResponseAsync(AssistantConversation conversation, CancellationToken cancellationToken)
    {
        var targetName = await TargetNameAsync(conversation.TargetAutomationId, cancellationToken);
        var paths = (await _paths.InspectAllAsync(ConversationPaths.Read(conversation), cancellationToken))
            .Where(p => p.Facts is not null).Select(p => p.Facts!).ToList();
        return new ConversationResponse(
            conversation.Id, conversation.Title, conversation.TargetAutomationId, targetName,
            conversation.TargetAutomationId is not null && targetName is null, conversation.CreatedAtUtc, conversation.UpdatedAtUtc,
            paths, conversation.Messages.OrderBy(m => m.Sequence).Select(AssistantReplyJson.ToResponse).ToList(),
            conversation.CheckCanSend(string.Empty).IsError);
    }
}
