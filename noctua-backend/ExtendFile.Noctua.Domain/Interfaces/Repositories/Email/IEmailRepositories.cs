using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Modules.Email.Aggregates;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Email;

public interface IEmailAccountRepository
{
    /// <summary>Rastreado, para alterar ou excluir.</summary>
    Task<EmailAccount?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> ExistsByNameAsync(string name, Guid? exceptId = null, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura.</summary>
    Task<EmailAccount?> GetReadOnlyByNameAsync(string name, CancellationToken cancellationToken = default);

    Task AddAsync(EmailAccount account, CancellationToken cancellationToken = default);

    void Remove(EmailAccount account);

    /// <summary>Somente leitura, por nome.</summary>
    Task<PaginedResult<EmailAccount>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default);
}

public interface IEmailTemplateRepository
{
    /// <summary>Rastreado, para alterar ou excluir.</summary>
    Task<EmailTemplate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura.</summary>
    Task<EmailTemplate?> GetReadOnlyAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> ExistsByNameAsync(string name, Guid? exceptId = null, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura.</summary>
    Task<EmailTemplate?> GetReadOnlyByNameAsync(string name, CancellationToken cancellationToken = default);

    Task AddAsync(EmailTemplate template, CancellationToken cancellationToken = default);

    void Remove(EmailTemplate template);

    /// <summary>Somente leitura, por nome.</summary>
    Task<PaginedResult<EmailTemplate>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default);
}

public interface IAutomationEmailRepository
{
    /// <summary>Rastreado, para alterar ou excluir.</summary>
    Task<AutomationEmail?> GetByAutomationAsync(Guid automationId, CancellationToken cancellationToken = default);

    /// <summary>Nomes das automações (não excluídas) que usam a conta.</summary>
    Task<IReadOnlyList<string>> GetAutomationNamesByAccountAsync(Guid accountId, CancellationToken cancellationToken = default);

    /// <summary>Nomes das automações (não excluídas) que usam o modelo.</summary>
    Task<IReadOnlyList<string>> GetAutomationNamesByTemplateAsync(Guid templateId, CancellationToken cancellationToken = default);

    Task AddAsync(AutomationEmail rule, CancellationToken cancellationToken = default);

    void Remove(AutomationEmail rule);
}
