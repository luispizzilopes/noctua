using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Email;
using ExtendFile.Noctua.Domain.Modules.Email.Aggregates;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Infrastructure.Repositories.Email;

public class EmailAccountRepository : IEmailAccountRepository
{
    private readonly AppDbContext _context;

    public EmailAccountRepository(AppDbContext context) => _context = context;

    public Task<EmailAccount?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _context.Set<EmailAccount>().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<bool> ExistsByNameAsync(string name, Guid? exceptId = null, CancellationToken cancellationToken = default)
    {
        var trimmed = name.Trim();
        return _context.Set<EmailAccount>().AsNoTracking()
            .AnyAsync(x => x.Name == trimmed && (exceptId == null || x.Id != exceptId), cancellationToken);
    }

    public Task<EmailAccount?> GetReadOnlyByNameAsync(string name, CancellationToken cancellationToken = default)
        => _context.Set<EmailAccount>().AsNoTracking().FirstOrDefaultAsync(x => x.Name == name, cancellationToken);

    public async Task AddAsync(EmailAccount account, CancellationToken cancellationToken = default)
        => await _context.Set<EmailAccount>().AddAsync(account, cancellationToken);

    public void Remove(EmailAccount account) => _context.Set<EmailAccount>().Remove(account);

    public Task<PaginedResult<EmailAccount>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default)
        => _context.Set<EmailAccount>().AsNoTracking().OrderBy(x => x.Name).ToPaginedResultAsync(pagination, cancellationToken);
}

public class EmailTemplateRepository : IEmailTemplateRepository
{
    private readonly AppDbContext _context;

    public EmailTemplateRepository(AppDbContext context) => _context = context;

    public Task<EmailTemplate?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => _context.Set<EmailTemplate>().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<EmailTemplate?> GetReadOnlyAsync(Guid id, CancellationToken cancellationToken = default)
        => _context.Set<EmailTemplate>().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<bool> ExistsByNameAsync(string name, Guid? exceptId = null, CancellationToken cancellationToken = default)
    {
        var trimmed = name.Trim();
        return _context.Set<EmailTemplate>().AsNoTracking()
            .AnyAsync(x => x.Name == trimmed && (exceptId == null || x.Id != exceptId), cancellationToken);
    }

    public Task<EmailTemplate?> GetReadOnlyByNameAsync(string name, CancellationToken cancellationToken = default)
        => _context.Set<EmailTemplate>().AsNoTracking().FirstOrDefaultAsync(x => x.Name == name, cancellationToken);

    public async Task AddAsync(EmailTemplate template, CancellationToken cancellationToken = default)
        => await _context.Set<EmailTemplate>().AddAsync(template, cancellationToken);

    public void Remove(EmailTemplate template) => _context.Set<EmailTemplate>().Remove(template);

    public Task<PaginedResult<EmailTemplate>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default)
        => _context.Set<EmailTemplate>().AsNoTracking().OrderBy(x => x.Name).ToPaginedResultAsync(pagination, cancellationToken);
}

public class AutomationEmailRepository : IAutomationEmailRepository
{
    private readonly AppDbContext _context;

    public AutomationEmailRepository(AppDbContext context) => _context = context;

    public Task<AutomationEmail?> GetByAutomationAsync(Guid automationId, CancellationToken cancellationToken = default)
        => _context.Set<AutomationEmail>().FirstOrDefaultAsync(x => x.AutomationId == automationId, cancellationToken);

    public async Task<IReadOnlyList<string>> GetAutomationNamesByAccountAsync(Guid accountId, CancellationToken cancellationToken = default)
        => await NamesAsync(rule => rule.AccountId == accountId, cancellationToken);

    public async Task<IReadOnlyList<string>> GetAutomationNamesByTemplateAsync(Guid templateId, CancellationToken cancellationToken = default)
        => await NamesAsync(rule => rule.TemplateId == templateId, cancellationToken);

    public async Task AddAsync(AutomationEmail rule, CancellationToken cancellationToken = default)
        => await _context.Set<AutomationEmail>().AddAsync(rule, cancellationToken);

    public void Remove(AutomationEmail rule) => _context.Set<AutomationEmail>().Remove(rule);

    private async Task<List<string>> NamesAsync(System.Linq.Expressions.Expression<Func<AutomationEmail, bool>> filter, CancellationToken cancellationToken)
        => await _context.Set<AutomationEmail>().AsNoTracking().Where(filter)
            .Join(_context.Set<AutomationAggregate>().AsNoTracking().Where(a => a.DeletedAtUtc == null),
                rule => rule.AutomationId, automation => automation.Id, (rule, automation) => automation.Name)
            .OrderBy(name => name)
            .ToListAsync(cancellationToken);
}
