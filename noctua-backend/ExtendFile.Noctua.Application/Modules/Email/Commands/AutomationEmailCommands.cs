using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Email.Requests;
using ExtendFile.Noctua.Application.Modules.Email.Responses;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Email.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Email.Constants;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Email.Commands;

/// <summary>Cria ou substitui o envio de e-mail da automação (um por automação).</summary>
public record SaveAutomationEmailCommand(Guid AutomationId, AutomationEmailRequest Request) : IRequest<ErrorOr<AutomationEmailResponse>>;

public record RemoveAutomationEmailCommand(Guid AutomationId) : IRequest<ErrorOr<Deleted>>;

public class SaveAutomationEmailCommandValidator : AbstractValidator<SaveAutomationEmailCommand>
{
    public SaveAutomationEmailCommandValidator() => RuleFor(x => x.Request).NotNull().WithMessage("Informe a configuração do e-mail.");
}

public class AutomationEmailCommandHandlers :
    IRequestHandler<SaveAutomationEmailCommand, ErrorOr<AutomationEmailResponse>>,
    IRequestHandler<RemoveAutomationEmailCommand, ErrorOr<Deleted>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public AutomationEmailCommandHandlers(IUnitOfWork unitOfWork, IClock clock)
    {
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ErrorOr<AutomationEmailResponse>> Handle(SaveAutomationEmailCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(command.AutomationId, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        var account = await _unitOfWork.EmailAccountRepository.GetByIdAsync(request.AccountId, cancellationToken);
        if (account is null)
            return EmailErrors.AccountNotFound;

        if (request.TemplateId is { } templateId && await _unitOfWork.EmailTemplateRepository.GetReadOnlyAsync(templateId, cancellationToken) is null)
            return EmailErrors.TemplateNotFound;

        var now = _clock.UtcNow;
        var rule = await _unitOfWork.AutomationEmailRepository.GetByAutomationAsync(command.AutomationId, cancellationToken);
        if (rule is null)
        {
            var created = AutomationEmail.Create(
                command.AutomationId, request.Enabled, request.AccountId, request.Recipients, request.SendOn,
                request.Subject, request.TemplateId, request.Message, now);
            if (created.IsError)
                return created.Errors;

            rule = created.Value;
            await _unitOfWork.AutomationEmailRepository.AddAsync(rule, cancellationToken);
        }
        else
        {
            var updated = rule.Update(
                request.Enabled, request.AccountId, request.Recipients, request.SendOn, request.Subject, request.TemplateId, request.Message, now);
            if (updated.IsError)
                return updated.Errors;
        }

        await _unitOfWork.CommitAsync(cancellationToken);
        return AutomationEmailResponse.From(rule);
    }

    public async Task<ErrorOr<Deleted>> Handle(RemoveAutomationEmailCommand command, CancellationToken cancellationToken)
    {
        var rule = await _unitOfWork.AutomationEmailRepository.GetByAutomationAsync(command.AutomationId, cancellationToken);
        if (rule is null)
            return EmailErrors.RuleNotFound;

        _unitOfWork.AutomationEmailRepository.Remove(rule);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Deleted;
    }
}
