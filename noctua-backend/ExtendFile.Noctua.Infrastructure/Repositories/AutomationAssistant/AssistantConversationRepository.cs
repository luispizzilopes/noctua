using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.AutomationAssistant;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Aggregates;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace ExtendFile.Noctua.Infrastructure.Repositories.AutomationAssistant;

public class AssistantConversationRepository : IAssistantConversationRepository
{
    private readonly AppDbContext _context;

    public AssistantConversationRepository(AppDbContext context)
    {
        _context = context;
    }

    private DbSet<AssistantConversation> Conversations => _context.Set<AssistantConversation>();

    public Task<AssistantConversation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Conversations.Include(x => x.Messages).FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task AddAsync(AssistantConversation conversation, CancellationToken cancellationToken = default)
        => await Conversations.AddAsync(conversation, cancellationToken);

    public void Remove(AssistantConversation conversation) => Conversations.Remove(conversation);

    // Conversa sem mensagem (criada só para anexar um caminho) não vai para a lista.
    public Task<PaginedResult<AssistantConversation>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default)
        => Conversations.AsNoTracking()
            .Where(x => x.Messages.Any())
            .OrderByDescending(x => x.UpdatedAtUtc).ThenByDescending(x => x.Id)
            .ToPaginedResultAsync(pagination, cancellationToken);
}
