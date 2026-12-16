namespace ExtendFile.Noctua.Application.Modules.Execution.Requests;

/// <param name="Variables">Valores que substituem os padrões das variáveis só nessa execução.</param>
public record RunAutomationRequest(Dictionary<string, string>? Variables = null);

/// <param name="FromFailedStep">Verdadeiro: recomeça da etapa em que parou, reaproveitando as saídas anteriores.</param>
public record RerunRequest(bool FromFailedStep = false);
