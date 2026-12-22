namespace ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

/// <summary>
/// De onde uma execução retomada veio: a execução original, a etapa que o usuário escolheu para recomeçar e os ajustes
/// valendo só para esta execução, sem criar versão da automação (RN-E13, RN-E14).
/// </summary>
/// <param name="FromStepKey">A etapa escolhida; a execução pode começar antes dela quando ela está dentro de uma repetição por item.</param>
/// <param name="InstructionOverride">Instrução alternativa da etapa escolhida.</param>
/// <param name="VariableOverrides">Valores que substituem os da execução original, para a execução toda.</param>
public sealed record ResumeOrigin(
    Guid RunId, string FromStepKey, string? InstructionOverride, IReadOnlyDictionary<string, string> VariableOverrides)
{
    /// <summary>Igualdade por valor, inclusive nos ajustes (o dicionário sozinho compararia por referência).</summary>
    public bool Equals(ResumeOrigin? other)
        => other is not null
           && RunId == other.RunId
           && FromStepKey == other.FromStepKey
           && InstructionOverride == other.InstructionOverride
           && VariableOverrides.Count == other.VariableOverrides.Count
           && VariableOverrides.All(v => other.VariableOverrides.TryGetValue(v.Key, out var value) && value == v.Value);

    public override int GetHashCode()
        => HashCode.Combine(RunId, FromStepKey, InstructionOverride, VariableOverrides.Count);
}
