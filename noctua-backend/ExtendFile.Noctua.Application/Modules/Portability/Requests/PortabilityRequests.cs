using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Application.Modules.Portability.Requests;

/// <param name="IncludeDependencies">
/// Inclui no arquivo os perfis de modelo usados pelas automações escolhidas e a estrutura dos quadros de destino.
/// </param>
public record ExportPackageRequest(
    IReadOnlyList<Guid>? AutomationIds = null,
    IReadOnlyList<Guid>? ModelProfileIds = null,
    IReadOnlyList<Guid>? BoardIds = null,
    bool IncludeDependencies = false);

public enum ImportItemKind
{
    Automation = 1,
    ModelProfile = 2,
    Board = 3
}

public enum ImportAction
{
    /// <summary>Perfis e quadros: reaproveita o que já existe, sem sobrescrever (padrão).</summary>
    UseExisting = 1,

    /// <summary>Cria uma cópia com <c>NewName</c>.</summary>
    Copy = 2,

    /// <summary>Automações e perfis: substitui o existente (a automação ganha uma nova versão).</summary>
    Replace = 3
}

/// <summary>O que fazer com um item do arquivo cujo nome já existe (RN-A15).</summary>
public record ImportDecision(ImportItemKind Kind, string Name, ImportAction Action, string? NewName = null);

/// <param name="WorkspaceId">Pendência de espaço de trabalho: o espaço cadastrado que passa a ser usado.</param>
public record ResolvePendencyRequest(Guid? WorkspaceId = null);
