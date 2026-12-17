using ErrorOr;
using ExtendFile.Noctua.Application.Modules.Email.Responses;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Email.Constants;
using MediatR;

namespace ExtendFile.Noctua.Application.Modules.Email.Queries;

public record ListEmailAccountsQuery(PaginationParams Pagination) : IRequest<ErrorOr<PaginedResult<EmailAccountResponse>>>;

public record GetEmailAccountQuery(Guid Id) : IRequest<ErrorOr<EmailAccountResponse>>;

public record ListEmailTemplatesQuery(PaginationParams Pagination) : IRequest<ErrorOr<PaginedResult<EmailTemplateResponse>>>;

public record GetEmailTemplateQuery(Guid Id) : IRequest<ErrorOr<EmailTemplateResponse>>;

public record GetAutomationEmailQuery(Guid AutomationId) : IRequest<ErrorOr<AutomationEmailResponse>>;

public class EmailQueryHandlers :
    IRequestHandler<ListEmailAccountsQuery, ErrorOr<PaginedResult<EmailAccountResponse>>>,
    IRequestHandler<GetEmailAccountQuery, ErrorOr<EmailAccountResponse>>,
    IRequestHandler<ListEmailTemplatesQuery, ErrorOr<PaginedResult<EmailTemplateResponse>>>,
    IRequestHandler<GetEmailTemplateQuery, ErrorOr<EmailTemplateResponse>>,
    IRequestHandler<GetAutomationEmailQuery, ErrorOr<AutomationEmailResponse>>
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly ISecretProtector _protector;

    public EmailQueryHandlers(IUnitOfWork unitOfWork, ISecretProtector protector)
    {
        _unitOfWork = unitOfWork;
        _protector = protector;
    }

    public async Task<ErrorOr<PaginedResult<EmailAccountResponse>>> Handle(ListEmailAccountsQuery query, CancellationToken cancellationToken)
    {
        var page = await _unitOfWork.EmailAccountRepository.ListAsync(query.Pagination, cancellationToken);
        return new PaginedResult<EmailAccountResponse>
        {
            // Decifrar só para saber se é legível; a senha nunca sai desta linha.
            Items = page.Items.Select(a => EmailAccountResponse.From(a, !a.HasPassword || _protector.TryUnprotect(a.EncryptedPassword!, out _))).ToList(),
            TotalCount = page.TotalCount, Page = page.Page, PageSize = page.PageSize
        };
    }

    public async Task<ErrorOr<EmailAccountResponse>> Handle(GetEmailAccountQuery query, CancellationToken cancellationToken)
    {
        var account = await _unitOfWork.EmailAccountRepository.GetByIdAsync(query.Id, cancellationToken);
        return account is null
            ? EmailErrors.AccountNotFound
            : EmailAccountResponse.From(account, !account.HasPassword || _protector.TryUnprotect(account.EncryptedPassword!, out _));
    }

    public async Task<ErrorOr<PaginedResult<EmailTemplateResponse>>> Handle(ListEmailTemplatesQuery query, CancellationToken cancellationToken)
    {
        var page = await _unitOfWork.EmailTemplateRepository.ListAsync(query.Pagination, cancellationToken);
        return new PaginedResult<EmailTemplateResponse>
        {
            Items = page.Items.Select(EmailTemplateResponse.From).ToList(),
            TotalCount = page.TotalCount, Page = page.Page, PageSize = page.PageSize
        };
    }

    public async Task<ErrorOr<EmailTemplateResponse>> Handle(GetEmailTemplateQuery query, CancellationToken cancellationToken)
    {
        var template = await _unitOfWork.EmailTemplateRepository.GetReadOnlyAsync(query.Id, cancellationToken);
        return template is null ? EmailErrors.TemplateNotFound : EmailTemplateResponse.From(template);
    }

    public async Task<ErrorOr<AutomationEmailResponse>> Handle(GetAutomationEmailQuery query, CancellationToken cancellationToken)
    {
        var automation = await _unitOfWork.AutomationRepository.GetByIdAsync(query.AutomationId, cancellationToken);
        if (automation is null)
            return AutomationErrors.NotFound;

        var rule = await _unitOfWork.AutomationEmailRepository.GetByAutomationAsync(query.AutomationId, cancellationToken);
        return rule is null ? EmailErrors.RuleNotFound : AutomationEmailResponse.From(rule);
    }
}
