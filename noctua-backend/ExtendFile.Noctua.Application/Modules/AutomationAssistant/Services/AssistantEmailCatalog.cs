using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.UnitOfWork;

namespace ExtendFile.Noctua.Application.Modules.AutomationAssistant.Services;

/// <summary>
/// O que o assistente pode citar pelo nome, e só nomes: contas e modelos de e-mail (nunca servidor, usuário nem senha), nomes de
/// segredos (nunca valores), hosts de rede interna liberados para as etapas HTTP (RN-H11) e se há URL pública para o callback (a URL em si não vai, só se existe; RN-H37).
/// </summary>
public sealed record AssistantEmailCatalog(
    IReadOnlyList<string> Accounts, IReadOnlyList<string> Templates,
    IReadOnlyList<string>? Secrets = null, IReadOnlyList<string>? HttpHosts = null, bool CallbackPublicUrlConfigured = false)
{
    public static async Task<AssistantEmailCatalog> LoadAsync(IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        var everything = new PaginationParams { Page = 1, PageSize = PaginationParams.MaxPageSize };
        var accounts = await unitOfWork.EmailAccountRepository.ListAsync(everything, cancellationToken);
        var templates = await unitOfWork.EmailTemplateRepository.ListAsync(everything, cancellationToken);
        var secrets = await unitOfWork.SecretRepository.ListAsync(everything, cancellationToken);
        var settings = await unitOfWork.InstanceSettingsRepository.GetSnapshotAsync(cancellationToken);
        return new AssistantEmailCatalog(
            accounts.Items.Select(a => a.Name).ToList(), templates.Items.Select(t => t.Name).ToList(),
            secrets.Items.Select(s => s.Name).ToList(), settings.HttpHosts, settings.CallbackConfig.PublicBaseUrl is not null);
    }
}
