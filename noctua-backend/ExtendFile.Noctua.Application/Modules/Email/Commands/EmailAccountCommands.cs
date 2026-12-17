using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Email.Requests;
using ExtendFile.Noctua.Application.Modules.Email.Responses;
using ExtendFile.Noctua.Application.Modules.Email.Services;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Email.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Email.Constants;
using FluentValidation;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Email.Commands;

public record CreateEmailAccountCommand(EmailAccountRequest Request) : IRequest<ErrorOr<EmailAccountResponse>>;

public record UpdateEmailAccountCommand(Guid Id, EmailAccountRequest Request) : IRequest<ErrorOr<EmailAccountResponse>>;

public record DeleteEmailAccountCommand(Guid Id) : IRequest<ErrorOr<Deleted>>;

/// <summary>Envia uma mensagem de teste pela conta, para conferir servidor, porta e login.</summary>
public record TestEmailAccountCommand(Guid Id, TestEmailAccountRequest Request) : IRequest<ErrorOr<Success>>;

public static class EmailAccountRules
{
    public const int PasswordMaxLength = 1_000;
    public const string PasswordTooLong = "A senha deve ter no máximo 1.000 caracteres.";
}

public class CreateEmailAccountCommandValidator : AbstractValidator<CreateEmailAccountCommand>
{
    public CreateEmailAccountCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().WithMessage("Informe os dados da conta.");
        RuleFor(x => x.Request.Password).MaximumLength(EmailAccountRules.PasswordMaxLength)
            .WithMessage(EmailAccountRules.PasswordTooLong).When(x => x.Request is not null);
    }
}

public class UpdateEmailAccountCommandValidator : AbstractValidator<UpdateEmailAccountCommand>
{
    public UpdateEmailAccountCommandValidator()
    {
        RuleFor(x => x.Request).NotNull().WithMessage("Informe os dados da conta.");
        RuleFor(x => x.Request.Password).MaximumLength(EmailAccountRules.PasswordMaxLength)
            .WithMessage(EmailAccountRules.PasswordTooLong).When(x => x.Request is not null);
    }
}

public class EmailAccountCommandHandlers :
    IRequestHandler<CreateEmailAccountCommand, ErrorOr<EmailAccountResponse>>,
    IRequestHandler<UpdateEmailAccountCommand, ErrorOr<EmailAccountResponse>>,
    IRequestHandler<DeleteEmailAccountCommand, ErrorOr<Deleted>>,
    IRequestHandler<TestEmailAccountCommand, ErrorOr<Success>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISecretProtector _protector;
    private readonly IClock _clock;
    private readonly EmailDispatcher _dispatcher;

    public EmailAccountCommandHandlers(IUnitOfWork unitOfWork, ISecretProtector protector, IClock clock, EmailDispatcher dispatcher)
    {
        _unitOfWork = unitOfWork;
        _protector = protector;
        _clock = clock;
        _dispatcher = dispatcher;
    }

    public async Task<ErrorOr<EmailAccountResponse>> Handle(CreateEmailAccountCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        if (await _unitOfWork.EmailAccountRepository.ExistsByNameAsync(request.Name ?? string.Empty, null, cancellationToken))
            return EmailErrors.AccountNameInUse;

        // O texto puro some aqui: a partir daqui só existe a senha cifrada.
        var account = EmailAccount.Create(
            request.Name, request.Host, request.Port, request.Security, request.Username,
            string.IsNullOrEmpty(request.Password) ? null : _protector.Protect(request.Password),
            request.FromAddress, request.FromName, _clock.UtcNow);
        if (account.IsError)
            return account.Errors;

        await _unitOfWork.EmailAccountRepository.AddAsync(account.Value, cancellationToken);
        await _unitOfWork.CommitAsync(cancellationToken);
        return EmailAccountResponse.From(account.Value, readable: true);
    }

    public async Task<ErrorOr<EmailAccountResponse>> Handle(UpdateEmailAccountCommand command, CancellationToken cancellationToken)
    {
        var request = command.Request;
        var account = await _unitOfWork.EmailAccountRepository.GetByIdAsync(command.Id, cancellationToken);
        if (account is null)
            return EmailErrors.AccountNotFound;

        if (await _unitOfWork.EmailAccountRepository.ExistsByNameAsync(request.Name ?? string.Empty, account.Id, cancellationToken))
            return EmailErrors.AccountNameInUse;

        var updated = account.Update(
            request.Name, request.Host, request.Port, request.Security, request.Username,
            request.Password is null ? null : request.Password.Length == 0 ? string.Empty : _protector.Protect(request.Password),
            request.FromAddress, request.FromName, _clock.UtcNow);
        if (updated.IsError)
            return updated.Errors;

        await _unitOfWork.CommitAsync(cancellationToken);

        // Uma senha recém-gravada com as chaves atuais está legível; senão, confere o que já estava guardado.
        var readable = !account.HasPassword || request.Password is { Length: > 0 } || _protector.TryUnprotect(account.EncryptedPassword!, out _);
        return EmailAccountResponse.From(account, readable);
    }

    public async Task<ErrorOr<Deleted>> Handle(DeleteEmailAccountCommand command, CancellationToken cancellationToken)
    {
        var account = await _unitOfWork.EmailAccountRepository.GetByIdAsync(command.Id, cancellationToken);
        if (account is null)
            return EmailErrors.AccountNotFound;

        var automations = await _unitOfWork.AutomationEmailRepository.GetAutomationNamesByAccountAsync(account.Id, cancellationToken);
        if (automations.Count > 0)
            return EmailErrors.AccountInUse(automations);

        _unitOfWork.EmailAccountRepository.Remove(account);
        await _unitOfWork.CommitAsync(cancellationToken);
        return Result.Deleted;
    }

    public async Task<ErrorOr<Success>> Handle(TestEmailAccountCommand command, CancellationToken cancellationToken)
    {
        var account = await _unitOfWork.EmailAccountRepository.GetByIdAsync(command.Id, cancellationToken);
        if (account is null)
            return EmailErrors.AccountNotFound;

        return await _dispatcher.SendTestAsync(account, command.Request?.To ?? string.Empty, cancellationToken);
    }
}
