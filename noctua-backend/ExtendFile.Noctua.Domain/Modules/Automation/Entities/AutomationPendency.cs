using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Entities;

/// <summary>Pendência ainda não criada: tipo, nome, o que se espera e as etapas afetadas.</summary>
public sealed record PendencySpec(PendencyKind Kind, string Key, WorkspaceKind? Expects, IReadOnlyList<string> StepKeys);

/// <summary>
/// Algo que a importação não pôde trazer e que quem importou precisa resolver (RN-A13, RN-A14): o espaço de
/// trabalho que as etapas usavam (<see cref="Key"/> é o nome dele) ou um segredo citado nas instruções. Enquanto houver
/// pendência, a automação não pode ser ativada.
/// </summary>
public class AutomationPendency
{
    public Guid Id { get; private set; }
    public PendencyKind Kind { get; private set; }
    public string Key { get; private set; } = string.Empty;

    /// <summary>Tipo de espaço esperado (repositório ou pasta); só para <see cref="PendencyKind.Workspace"/>.</summary>
    public WorkspaceKind? Expects { get; private set; }

    /// <summary>Chaves das etapas que passam a usar o espaço escolhido.</summary>
    public IReadOnlyList<string> StepKeys { get; private set; } = [];

    private AutomationPendency() { }

    internal AutomationPendency(PendencySpec spec)
    {
        Id = Guid.NewGuid();
        Kind = spec.Kind;
        Key = spec.Key;
        Expects = spec.Expects;
        StepKeys = spec.StepKeys;
    }

    internal void SetStepKeys(IReadOnlyList<string> stepKeys) => StepKeys = stepKeys;

    public string Describe() => Kind switch
    {
        PendencyKind.Workspace => $"espaço de trabalho \"{Key}\"" + (Expects == WorkspaceKind.Repository ? " (repositório)" : Expects == WorkspaceKind.Folder ? " (pasta)" : ""),
        _ => $"segredo {Key}"
    };
}
