using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Organization.Constants;

namespace ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;

/// <summary>
/// Pasta de automações (RN-A17): até <see cref="MaxDepth"/> níveis, nome único dentro da mesma pasta pai. O
/// <see cref="Path"/> ("Projetos/Kerdos") é materializado para o filtro "pasta com subpastas"; quem renomeia ou move
/// passa as subpastas para o agregado recalcular o caminho delas.
/// </summary>
public class Folder : AggregateRoot<Guid>
{
    public const int MaxDepth = 3;
    public const int NameMaxLength = 60;
    public const char Separator = '/';

    public string Name { get; private set; } = string.Empty;
    public Guid? ParentId { get; private set; }

    /// <summary>Nomes do caminho da raiz até esta pasta, separados por <c>/</c>.</summary>
    public string Path { get; private set; } = string.Empty;

    /// <summary>1 para pastas na raiz.</summary>
    public int Depth { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private Folder() { }

    /// <param name="parent">Pasta pai; nulo cria na raiz.</param>
    /// <param name="siblingNames">Nomes que já existem dentro do pai (ou na raiz).</param>
    public static ErrorOr<Folder> Create(string? name, Folder? parent, IEnumerable<string> siblingNames, DateTime nowUtc)
    {
        var clean = CleanName(name);
        if (clean is null)
            return OrganizationErrors.FolderNameInvalid;

        var depth = (parent?.Depth ?? 0) + 1;
        if (depth > MaxDepth)
            return OrganizationErrors.FolderDepthExceeded;
        if (HasName(siblingNames, clean))
            return OrganizationErrors.FolderNameInUse;

        return new Folder
        {
            Id = Guid.NewGuid(),
            Name = clean,
            ParentId = parent?.Id,
            Path = parent is null ? clean : parent.Path + Separator + clean,
            Depth = depth,
            CreatedAtUtc = nowUtc,
            UpdatedAtUtc = nowUtc
        };
    }

    public ErrorOr<Success> Rename(string? name, IEnumerable<string> siblingNames, IEnumerable<Folder> descendants, DateTime nowUtc)
    {
        var clean = CleanName(name);
        if (clean is null)
            return OrganizationErrors.FolderNameInvalid;
        if (HasName(siblingNames, clean))
            return OrganizationErrors.FolderNameInUse;

        var oldPath = Path;
        Name = clean;
        Path = ParentPrefix(oldPath) + clean;
        UpdatedAtUtc = nowUtc;
        foreach (var descendant in descendants)
            descendant.Rebase(oldPath, Path, 0, nowUtc);
        return Result.Success;
    }

    /// <summary>Move para <paramref name="newParent"/> (nulo = raiz). <paramref name="descendants"/> são todas as subpastas desta pasta.</summary>
    public ErrorOr<Success> Move(Folder? newParent, IEnumerable<string> siblingNames, IReadOnlyCollection<Folder> descendants, DateTime nowUtc)
    {
        if (newParent is not null && (newParent.Id == Id || newParent.Path.StartsWith(Path + Separator, StringComparison.OrdinalIgnoreCase)))
            return OrganizationErrors.FolderCycle;

        var newDepth = (newParent?.Depth ?? 0) + 1;
        var delta = newDepth - Depth;
        var deepest = Math.Max(Depth, descendants.Select(d => d.Depth).DefaultIfEmpty(Depth).Max());
        if (deepest + delta > MaxDepth)
            return OrganizationErrors.FolderDepthExceeded;
        if (HasName(siblingNames, Name))
            return OrganizationErrors.FolderNameInUse;

        var oldPath = Path;
        ParentId = newParent?.Id;
        Path = newParent is null ? Name : newParent.Path + Separator + Name;
        Depth = newDepth;
        UpdatedAtUtc = nowUtc;
        foreach (var descendant in descendants)
            descendant.Rebase(oldPath, Path, delta, nowUtc);
        return Result.Success;
    }

    /// <summary>
    /// Sobe as subpastas diretas para o pai desta pasta, que está para ser excluída (RN-A18). Cada subpasta (e as dela)
    /// perde um nível e ganha o novo caminho. <paramref name="childrenWithDescendants"/>: filhas diretas e seus descendentes.
    /// </summary>
    public ErrorOr<Success> LiftChildren(
        IReadOnlyCollection<Folder> directChildren, IReadOnlyCollection<Folder> allDescendants, IEnumerable<string> parentSiblingNames, DateTime nowUtc)
    {
        var taken = new HashSet<string>(parentSiblingNames, StringComparer.OrdinalIgnoreCase);
        // O próprio nome sai da conta: a pasta excluída libera o lugar.
        taken.Remove(Name);
        foreach (var child in directChildren)
        {
            if (!taken.Add(child.Name))
                return OrganizationErrors.FolderNameInUse;
        }

        var parentPath = ParentPrefix(Path);
        foreach (var child in directChildren)
        {
            var oldPath = child.Path;
            child.ParentId = ParentId;
            child.Path = parentPath + child.Name;
            child.Depth = Depth;
            child.UpdatedAtUtc = nowUtc;
            foreach (var descendant in allDescendants.Where(d => d.Path.StartsWith(oldPath + Separator, StringComparison.OrdinalIgnoreCase)))
                descendant.Rebase(oldPath, child.Path, -1, nowUtc);
        }

        return Result.Success;
    }

    private void Rebase(string oldPrefix, string newPrefix, int depthDelta, DateTime nowUtc)
    {
        Path = newPrefix + Path[oldPrefix.Length..];
        Depth += depthDelta;
        UpdatedAtUtc = nowUtc;
    }

    /// <summary>"A/B/C" → "A/B/"; "A" → "".</summary>
    private static string ParentPrefix(string path)
    {
        var index = path.LastIndexOf(Separator);
        return index < 0 ? string.Empty : path[..(index + 1)];
    }

    private static string? CleanName(string? name)
    {
        var clean = name?.Trim() ?? string.Empty;
        return clean.Length is 0 or > NameMaxLength || clean.Contains('/') || clean.Contains('\\') ? null : clean;
    }

    private static bool HasName(IEnumerable<string> names, string name)
        => names.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Divide "A/B/C" nos nomes; nulo quando algum segmento é vazio ou o caminho passa do limite.</summary>
    public static IReadOnlyList<string>? ParsePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return null;
        var parts = path.Split(Separator).Select(p => p.Trim()).ToList();
        return parts.Count > MaxDepth || parts.Any(p => CleanName(p) is null) ? null : parts;
    }
}
