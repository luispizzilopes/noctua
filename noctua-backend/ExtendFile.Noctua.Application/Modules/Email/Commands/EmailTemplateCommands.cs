using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Email.Requests;
using ExtendFile.Noctua.Application.Modules.Email.Responses;
using ExtendFile.Noctua.Application.Modules.Email.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Email.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Email.Constants;
using ExtendFile.Noctua.Domain.Modules.Email.Services;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Email.Commands;

public record CreateEmailTemplateCommand(EmailTemplateRequest Request) : IRequest<ErrorOr<EmailTemplateResponse>>;

public record UpdateEmailTemplateCommand(Guid Id, EmailTemplateRequest Request) : IRequest<ErrorOr<EmailTemplateResponse>>;

public record DeleteEmailTemplateCommand(Guid Id) : IRequest<ErrorOr<Deleted>>;

/// <summary>Mostra como o modelo ficaria com dados de exemplo, sem salvar nada.</summary>
public record PreviewEmailTemplateCommand(PreviewEmailTemplateRequest Request) : IRequest<ErrorOr<EmailPreviewResponse>>;

public class CreateEmailTemplateCommandValidator : AbstractValidator<CreateEmailTemplateCommand>
{
    public CreateEmailTemplateCommandValidator() => RuleFor(x => x.Request).NotNull().WithMessage("Informe os dados do modelo.");
}

public class UpdateEmailTemplateCommandValidator : AbstractValidator<UpdateEmailTemplateCommand>
{
    public UpdateEmailTemplateCommandValidator() => RuleFor(x => x.Request).NotNull().WithMessage("Informe os dados do modelo.");
}

public class PreviewEmailTemplateCommandValidator : AbstractValidator<PreviewEmailTemplateCommand>
{
    public PreviewEmailTemplateCommandValidator() => RuleFor(x => x.Request).NotNull().WithMessage("Informe o modelo.");
}

public class EmailTemplateCommandHandlers :
    IRequestHandler<CreateEmailTemplateCommand, ErrorOr<EmailTemplateResponse>>,
    IRequestHandler<UpdateEmailTemplateCommand, ErrorOr<EmailTemplateResponse>>,
    IRequestHandler<DeleteEmailTemplateCommand, ErrorOr<Deleted>>,
    IRequestHandler<PreviewEmailTemplateCommand, ErrorOr<EmailPreviewResponse>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;
    private readonly EmailDispatcher _dispatcher;

    public EmailTemplateCommandHandlers(IUnitOfWork unitOfWork, IClock clock, EmailDispatcher dispatcher)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
        _dispatcher = dispatcher;
    }

    public async Task<ErrorOr<EmailTemplateResponse>> Handle(CreateEmailTemplateCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        if (await _unitOfWork.EmailTemplateRepository.ExistsByNameAsync(request.Name ?? string.Empty, null, cancellationToken))
            return EmailErrors.TemplateNameInUse;

        var template = EmailTemplate.Create(request.Name, request.Description, request.Subject, request.Body, request.Format, _clock.UtcNow);
        if (template.IsError)
            return template.Errors;

        await _unitOfWork.EmailTemplateRepository.AddAsync(template.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return EmailTemplateResponse.From(template.Value);
    }

    public async Task<ErrorOr<EmailTemplateResponse>> Handle(UpdateEmailTemplateCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var template = await _unitOfWork.EmailTemplateRepository.GetByIdAsync(command.Id, cancellationToken);
        if (template is null)
            return EmailErrors.TemplateNotFound;

        if (await _unitOfWork.EmailTemplateRepository.ExistsByNameAsync(request.Name ?? string.Empty, template.Id, cancellationToken))
            return EmailErrors.TemplateNameInUse;

        var updated = template.Update(request.Name, request.Description, request.Subject, request.Body, request.Format, _clock.UtcNow);
        if (updated.IsError)
            return updated.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);
        return EmailTemplateResponse.From(template);
    }

    public async Task<ErrorOr<Deleted>> Handle(DeleteEmailTemplateCommand command, CancellationToken cancellationToken)
    {
        var template = await _unitOfWork.EmailTemplateRepository.GetByIdAsync(command.Id, cancellationToken);
        if (template is null)
            return EmailErrors.TemplateNotFound;

        var automations = await _unitOfWork.AutomationEmailRepository.GetAutomationNamesByTemplateAsync(template.Id, cancellationToken);
        if (automations.Count > 0)
            return EmailErrors.TemplateInUse(automations);

        _unitOfWork.EmailTemplateRepository.Remove(template);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Deleted;
    }

    public async Task<ErrorOr<EmailPreviewResponse>> Handle(PreviewEmailTemplateCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var context = await _dispatcher.BuildSampleContextAsync(cancellationToken);
        return new EmailPreviewResponse(
            EmailRenderer.RenderSubject(request.Subject, context),
            EmailRenderer.Render(request.Body, request.Format, context),
            request.Format);
    }
}
