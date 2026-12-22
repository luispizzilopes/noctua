using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Entities;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Application.Modules.Automation.Responses;

/// <summary>Um motivo pelo qual a automação ainda não pode ser ativada: o caminho do campo e a mensagem.</summary>
public record ProblemResponse(string Field, string Message)
{
    public static ProblemResponse From(Error error) => new(error.Code, error.Description);
}

public record PendencyResponse(Guid Id, PendencyKind Kind, string Key, WorkspaceKind? Expects, IReadOnlyList<string> Steps)
{
    public static PendencyResponse From(AutomationPendency pendency)
        => new(pendency.Id, pendency.Kind, pendency.Key, pendency.Expects, pendency.StepKeys);
}

/// <param name="Definition">A definição completa (etapas, ligações, gatilhos), no mesmo formato aceito ao salvar.</param>
/// <param name="ActivationProblems">O que falta para ativar (vazio = pronta). Em automações Ativas, o que deixou de valer.</param>
/// <param name="Pendencies">O que a importação deixou para resolver (espaços de trabalho e segredos); bloqueiam a ativação.</param>
/// <param name="HasUnrestrictedStep">Alguma etapa está no modo "sem restrições": a interface mostra o selo de alerta (RN-P04).</param>
public record AutomationResponse(
    Guid Id,
    AutomationStatus Status,
    int CurrentVersion,
    bool EverActivated,
    bool HasUnrestrictedStep,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    AutomationDocument Definition,
    IReadOnlyList<ProblemResponse> ActivationProblems,
    IReadOnlyList<PendencyResponse> Pendencies,
    Guid? FolderId = null)
{
    public static AutomationResponse From(AutomationAggregate automation, IEnumerable<Error> activationProblems) => new(
        automation.Id,
        automation.Status,
        automation.CurrentVersion,
        automation.EverActivated,
        automation.HasUnrestrictedStep,
        automation.CreatedAtUtc,
        automation.UpdatedAtUtc,
        automation.ToDocument(),
        activationProblems.Select(ProblemResponse.From).ToList(),
        automation.Pendencies.OrderBy(p => p.Kind).ThenBy(p => p.Key, StringComparer.OrdinalIgnoreCase).Select(PendencyResponse.From).ToList(),
        automation.FolderId);
}

public record AutomationSummaryResponse(
    Guid Id,
    string Name,
    string? Description,
    IReadOnlyList<string> Tags,
    AutomationStatus Status,
    int CurrentVersion,
    int StepCount,
    int TriggerCount,
    DestinationRef? Destination,
    bool HasUnrestrictedStep,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc,
    Guid? FolderId = null)
{
    public static AutomationSummaryResponse From(AutomationAggregate automation) => new(
        automation.Id,
        automation.Name,
        automation.Description,
        automation.Tags.Select(t => t.Value).Order(StringComparer.OrdinalIgnoreCase).ToList(),
        automation.Status,
        automation.CurrentVersion,
        automation.Steps.Count,
        automation.Triggers.Count,
        automation.Destination,
        automation.HasUnrestrictedStep,
        automation.CreatedAtUtc,
        automation.UpdatedAtUtc,
        automation.FolderId);
}

public record AutomationVersionResponse(int Number, DateTime CreatedAtUtc, bool IsCurrent)
{
    public static AutomationVersionResponse From(AutomationVersion version, int currentVersion)
        => new(version.Number, version.CreatedAtUtc, version.Number == currentVersion);
}

public record AutomationTemplateResponse(string Key, string Name, string? Description, int StepCount);
