using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Organization;

/// <param name="Tag">A etiqueta (somente leitura).</param>
/// <param name="AutomationCount">Automações não excluídas que a usam.</param>
public sealed record TagUsage(Tag Tag, int AutomationCount);

public interface ITagRepository
{
    /// <summary>Rastreada, para alterar ou excluir.</summary>
    Task<Tag?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Rastreada, pelo nome normalizado (<c>TagName.Normalize</c>).</summary>
    Task<Tag?> GetByNormalizedNameAsync(string normalizedName, CancellationToken cancellationToken = default);

    /// <summary>Rastreadas: as que existem entre os nomes normalizados, inclusive as acrescentadas e ainda não gravadas.</summary>
    Task<IReadOnlyList<Tag>> GetByNormalizedNamesAsync(IReadOnlyCollection<string> normalizedNames, CancellationToken cancellationToken = default);

    /// <summary>Somente leitura, por nome, com a quantidade de automações de cada uma.</summary>
    Task<IReadOnlyList<TagUsage>> ListWithUsageAsync(CancellationToken cancellationToken = default);

    Task AddAsync(Tag tag, CancellationToken cancellationToken = default);

    void Remove(Tag tag);
}
