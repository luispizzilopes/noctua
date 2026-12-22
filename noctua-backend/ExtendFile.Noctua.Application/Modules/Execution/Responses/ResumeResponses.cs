using ExtendFile.Noctua.Domain.Modules.Execution.Enums;

namespace ExtendFile.Noctua.Application.Modules.Execution.Responses;

/// <param name="Kind">"pull-request", "branch", "file" ou "link".</param>
public record ResumeEffectResponse(string StepKey, string StepName, string Kind, string Value);

/// <param name="StepKey">A etapa que o usuário pode escolher.</param>
/// <param name="State">Como terminou a última passagem da execução original por essa etapa.</param>
/// <param name="StartStepKey">Onde a nova execução começa; difere de <paramref name="StepKey"/> dentro de uma repetição por item (RN-S17).</param>
/// <param name="ReusedStepKeys">As etapas que ficam como reaproveitadas, sem chamar o Claude.</param>
/// <param name="ReusedOutputsAtUtc">Quando a mais recente das saídas reaproveitadas foi produzida; nulo se nada é reaproveitado.</param>
/// <param name="Warning">Aviso para a confirmação: reexecutar uma etapa de polling reenvia a requisição inicial e recomeça as consultas (RN-H26).</param>
/// <param name="Effects">O que as etapas reaproveitadas já fizeram fora do Noctua: PR aberto, branch, arquivos (RN-E14).</param>
public record ResumeStepOptionResponse(
    string StepKey, string StepName, StepRunState State, bool InsideRepeat, string StartStepKey, string StartStepName,
    IReadOnlyList<string> ReusedStepKeys, DateTime? ReusedOutputsAtUtc, IReadOnlyList<ResumeEffectResponse> Effects, string? Warning = null);

/// <param name="Steps">Só as etapas do caminho percorrido, na ordem em que rodaram; as que a execução não alcançou ficam de fora.</param>
public record ResumeOptionsResponse(Guid RunId, int AutomationVersion, IReadOnlyList<ResumeStepOptionResponse> Steps);
