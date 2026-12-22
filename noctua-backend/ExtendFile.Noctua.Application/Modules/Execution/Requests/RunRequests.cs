namespace ExtendFile.Noctua.Application.Modules.Execution.Requests;

/// <param name="Variables">Valores que substituem os padrões das variáveis só nessa execução.</param>
public record RunAutomationRequest(Dictionary<string, string>? Variables = null);

/// <param name="FromFailedStep">Verdadeiro: recomeça da etapa em que parou, reaproveitando as saídas anteriores.</param>
public record RerunRequest(bool FromFailedStep = false);

/// <param name="FromStepKey">A etapa a partir da qual retomar; precisa fazer parte do caminho que a execução percorreu (RN-E12).</param>
/// <param name="InstructionOverride">Instrução alternativa da etapa escolhida, só para a nova execução (RN-E13).</param>
/// <param name="VariableOverrides">Novos valores de variáveis, só para a nova execução (RN-E13).</param>
public record ResumeRequest(string FromStepKey, string? InstructionOverride = null, Dictionary<string, string>? VariableOverrides = null);

/// <param name="Summary">Resumo da saída editada (até 280 caracteres).</param>
/// <param name="Fields">Campos da saída editada (objeto JSON). Ausente: mantém os campos originais.</param>
public record EditedOutputRequest(string Summary, System.Text.Json.JsonElement? Fields = null);

/// <param name="EditedOutput">Saída da etapa anterior corrigida pelo usuário; vira a versão válida para as etapas seguintes (RN-S08).</param>
public record ApproveRequest(EditedOutputRequest? EditedOutput = null);

public enum RejectMode
{
    /// <summary>Termina a execução como Rejeitada (RN-S23).</summary>
    End = 1,

    /// <summary>Pede para a etapa anterior ser refeita, com um comentário obrigatório (RN-S24).</summary>
    Redo = 2
}

/// <param name="Comment">Motivo (opcional ao encerrar); o que mudar (obrigatório ao pedir para refazer).</param>
public record RejectRequest(RejectMode Mode, string? Comment = null);

/// <param name="Minutes">Quanto prorrogar o prazo da aprovação pendente, de 1 minuto a 30 dias (RN-S28).</param>
public record ExtendApprovalRequest(int Minutes);
