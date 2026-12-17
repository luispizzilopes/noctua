using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;

/// <summary>Os nomes das contas e dos modelos de e-mail cadastrados: só nomes, nunca servidor, usuário nem senha.</summary>
public sealed record AssistantEmailCatalog(IReadOnlyList<string> Accounts, IReadOnlyList<string> Templates)
{
    public static async Task<AssistantEmailCatalog> LoadAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var everything = new PaginationParams { Page = 1, PageSize = PaginationParams.MaxPageSize };
        var accounts = await unitOfWork.EmailAccountRepository.ListAsync(everything, cancellationToken);
        var templates = await unitOfWork.EmailTemplateRepository.ListAsync(everything, cancellationToken);
        return new AssistantEmailCatalog(accounts.Items.Select(a => a.Name).ToList(), templates.Items.Select(t => t.Name).ToList());
    }
}
