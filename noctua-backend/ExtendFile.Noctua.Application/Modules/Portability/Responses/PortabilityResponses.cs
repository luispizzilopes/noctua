using ExtendFile.Noctua.Application.Modules.Portability.Format;
using ExtendFile.Noctua.Application.Modules.Portability.Requests;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Application.Modules.Portability.Responses;

/// <summary>Arquivo pronto para baixar.</summary>
public record ExportedFile(string FileName, byte[] Content);

/// <param name="Actions">As escolhas aceitas para esse conflito.</param>
public record ImportConflict(string ExistingName, IReadOnlyList<ImportAction> Actions);

public record ImportStepSummary(
    string Key,
    string Name,
    ActionType ActionType,
    string Instruction,
    string? ModelProfile,
    string? Workspace,
    PermissionSet Permissions,
    bool Unrestricted,
    bool Optional,
    bool Repeats,
    int Links,
    StepHttp? Http = null);

public record ImportTriggerSummary(TriggerType Type, string Description);

/// <summary>
/// O que a automação pede, por inteiro, para a pessoa revisar antes de confirmar (RN-A14): instruções completas,
/// permissões, comandos, sites, integrações, etapas em modo "sem restrições", pendências e conflito de nome.
/// </summary>
public record ImportAutomationSummary(
    string Name,
    string? Description,
    IReadOnlyList<string> Tags,
    IReadOnlyList<VariableDocument> Variables,
    string? ModelProfile,
    PortableDestination? Destination,
    IReadOnlyList<ImportStepSummary> Steps,
    IReadOnlyList<ImportTriggerSummary> Triggers,
    IReadOnlyList<PortablePendency> Pendencies,
    IReadOnlyList<string> AllowedCommands,
    IReadOnlyList<string> AllowedSites,
    IReadOnlyList<string> McpServers,
    IReadOnlyList<string> UnrestrictedSteps,
    ImportConflict? Conflict,
    IReadOnlyList<string> Warnings,
    string? Folder = null);

public record ImportProfileSummary(string Name, string Model, string? FallbackModel, ImportConflict? Conflict);

public record ImportBoardSummary(string Name, IReadOnlyList<string> Columns, ImportConflict? Conflict);

/// <summary>Uma pasta que o arquivo usa: <c>IsNew</c> diz se será criada ou se a que já existe será reaproveitada (RN-A14).</summary>
public record ImportFolderSummary(string Path, bool IsNew);

/// <param name="AnalysisHash">SHA-256 do arquivo; a confirmação o exige, para garantir que se confirma o que foi visto.</param>
public record ImportAnalysisResponse(
    int FormatVersion,
    string? NoctuaVersion,
    string? Author,
    DateTime? ExportedAt,
    string AnalysisHash,
    IReadOnlyList<ImportAutomationSummary> Automations,
    IReadOnlyList<ImportProfileSummary> ModelProfiles,
    IReadOnlyList<ImportBoardSummary> Boards,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<ImportFolderSummary>? Folders = null);

public record ImportedItem(Guid Id, string Name, int? Version = null);

public record ImportResultResponse(
    IReadOnlyList<ImportedItem> CreatedAutomations,
    IReadOnlyList<ImportedItem> ReplacedAutomations,
    IReadOnlyList<string> CreatedModelProfiles,
    IReadOnlyList<string> ReplacedModelProfiles,
    IReadOnlyList<string> ReusedModelProfiles,
    IReadOnlyList<string> CreatedBoards,
    IReadOnlyList<string> ReusedBoards,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<string>? CreatedFolders = null);
