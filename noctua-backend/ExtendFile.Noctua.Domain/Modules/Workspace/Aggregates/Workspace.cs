using ErrorOr;
using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Domain.Modules.Workspace.Constants;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Workspace.Aggregates;

/// <summary>
/// Pasta ou repositório que o Noctua pode usar como local de trabalho das etapas (RN-P01).
/// O caminho guardado é o canônico (links simbólicos já resolvidos). Existência da pasta,
/// pastas sensíveis (RN-P02) e a leitura do git são verificadas por quem cria o agregado.
/// </summary>
public class Workspace : AggregateRoot<Guid>
{
    public const int NameMaxLength = 100;
    public const int PathMaxLength = 1000;
    public const int DescriptionMaxLength = 500;
    public const int BranchMaxLength = 200;

    public string Name { get; private set; } = string.Empty;
    public string Path { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public WorkspaceKind Kind { get; private set; }
    public string? BaseBranch { get; private set; }
    public LocalChangesPolicy LocalChangesPolicy { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private Workspace() { }

    public static ErrorOr<Workspace> Create(
        string name,
        string canonicalPath,
        string? description,
        WorkspaceKind kind,
        string? baseBranch,
        LocalChangesPolicy localChangesPolicy,
        DateTime nowUtc)
    {
        var workspace = new Workspace { Id = Guid.NewGuid(), CreatedAtUtc = nowUtc };
        var applied = workspace.Apply(name, canonicalPath, description, kind, baseBranch, localChangesPolicy, nowUtc);

        return applied.IsError ? applied.Errors : workspace;
    }

    public ErrorOr<Success> Update(
        string name,
        string canonicalPath,
        string? description,
        WorkspaceKind kind,
        string? baseBranch,
        LocalChangesPolicy localChangesPolicy,
        DateTime nowUtc)
        => Apply(name, canonicalPath, description, kind, baseBranch, localChangesPolicy, nowUtc);

    private ErrorOr<Success> Apply(
        string name,
        string canonicalPath,
        string? description,
        WorkspaceKind kind,
        string? baseBranch,
        LocalChangesPolicy localChangesPolicy,
        DateTime nowUtc)
    {
        var errors = new List<Error>();

        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length is 0 or > NameMaxLength)
            errors.Add(WorkspaceErrors.NameInvalid);

        if (string.IsNullOrWhiteSpace(canonicalPath) || canonicalPath.Length > PathMaxLength
            || !System.IO.Path.IsPathRooted(canonicalPath))
            errors.Add(WorkspaceErrors.PathNotAbsolute);

        var trimmedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (trimmedDescription is { Length: > DescriptionMaxLength })
            errors.Add(WorkspaceErrors.DescriptionInvalid);

        if (!Enum.IsDefined(kind))
            errors.Add(WorkspaceErrors.KindInvalid);
        if (!Enum.IsDefined(localChangesPolicy))
            errors.Add(WorkspaceErrors.PolicyInvalid);

        var trimmedBranch = string.IsNullOrWhiteSpace(baseBranch) ? null : baseBranch.Trim();
        if (kind == WorkspaceKind.Repository && (trimmedBranch is null || trimmedBranch.Length > BranchMaxLength))
            errors.Add(WorkspaceErrors.BaseBranchRequired);
        if (kind == WorkspaceKind.Folder && trimmedBranch is not null)
            errors.Add(WorkspaceErrors.BaseBranchNotApplicable);

        if (errors.Count > 0)
            return errors;

        Name = trimmedName;
        Path = canonicalPath;
        Description = trimmedDescription;
        Kind = kind;
        BaseBranch = trimmedBranch;
        LocalChangesPolicy = localChangesPolicy;
        UpdatedAtUtc = nowUtc;
        return Result.Success;
    }
}
