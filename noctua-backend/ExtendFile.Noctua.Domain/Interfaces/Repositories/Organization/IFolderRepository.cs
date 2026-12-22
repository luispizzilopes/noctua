using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;

namespace ExtendFile.Noctua.Domain.Interfaces.Repositories.Organization;

public interface IFolderRepository
{
    /// <summary>Rastreada, para alterar ou excluir.</summary>
    Task<Folder?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Rastreada, pelo caminho completo ("Projetos/Kerdos"), sem distinção de maiúsculas.</summary>
    Task<Folder?> GetByPathAsync(string path, CancellationToken cancellationToken = default);

    /// <summary>Rastreadas: todas as pastas, da raiz para baixo e por nome (a árvore sai de uma só consulta).</summary>
    Task<IReadOnlyList<Folder>> ListAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Rastreadas: as subpastas em qualquer nível, sem a própria pasta.</summary>
    Task<IReadOnlyList<Folder>> ListDescendantsAsync(Folder folder, CancellationToken cancellationToken = default);

    /// <summary>Nomes das pastas dentro de <paramref name="parentId"/> (nulo = raiz), sem a pasta <paramref name="excludeId"/>.</summary>
    Task<IReadOnlyList<string>> ListSiblingNamesAsync(Guid? parentId, Guid? excludeId = null, CancellationToken cancellationToken = default);

    /// <summary>Ids da pasta e, se pedido, de todas as subpastas. Vazio quando a pasta não existe.</summary>
    Task<IReadOnlyList<Guid>> ResolveIdsAsync(Guid folderId, bool includeSubfolders, CancellationToken cancellationToken = default);

    Task AddAsync(Folder folder, CancellationToken cancellationToken = default);

    void Remove(Folder folder);
}
