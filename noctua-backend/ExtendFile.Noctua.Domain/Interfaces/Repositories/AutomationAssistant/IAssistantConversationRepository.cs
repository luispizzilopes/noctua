using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Modules.AutomationAssistant.Aggregates;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.AutomationAssistant;

public interface IAssistantConversationRepository
{
    /// <summary>Rastreada, com as mensagens.</summary>
    Task<AssistantConversation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task AddAsync(AssistantConversation conversation, CancellationToken cancellationToken = default);

    void Remove(AssistantConversation conversation);

    /// <summary>Somente leitura, sem as mensagens, da mais recente para a mais antiga; só as que têm mensagens.</summary>
    Task<PaginedResult<AssistantConversation>> ListAsync(PaginationParams pagination, CancellationToken cancellationToken = default);
}
