using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Secret.Services;

namespace ExtendFile.Noctua.Application.Modules.Portability.Services;

/// <summary>Os nomes de segredos que uma etapa cita: na instrução e, na etapa HTTP, em URL, headers, query e body (RN-H15).</summary>
public static class PortabilitySecrets
{
    public static IReadOnlyList<string> Of(StepDocument step) => Of(step.Instruction, step.Http, step.Polling, step.Callback);

    public static IReadOnlyList<string> Of(string? instruction, StepHttp? http, StepPolling? polling = null, StepCallback? callback = null)
        => SecretReferences.Extract(instruction)
            .Concat((http?.Texts() ?? []).SelectMany(SecretReferences.Extract))
            .Concat((polling?.Texts() ?? []).SelectMany(SecretReferences.Extract))
            .Concat((callback?.Texts() ?? []).SelectMany(SecretReferences.Extract))
            .Distinct(StringComparer.Ordinal)
            .ToList();
}
