using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;

namespace ExtendFile.Noctua.Application.Modules.Instance.Responses;

/// <param name="Queue">Execuções rodando, na fila e em espera, e o limite simultâneo (RN-L01).</param>
public record InstanceStatusResponse(
    string Version, string DataFolder, string TimeZoneId, ClaudeCodeStatusResponse ClaudeCode, QueueStatusResponse Queue,
    AvailabilityResponse? Availability = null);

/// <summary>Se a instância inicia com o sistema e, havendo automação ativa sem isso, o alerta (RN-L07).</summary>
public record AvailabilityResponse(bool StartsWithSystem, string? Mechanism, string? Detail, string? Warning);

/// <summary>
/// O Claude Code da máquina. Só diz se está instalado, a versão, se a forma de acesso é conta ou chave de API e se está
/// pronto; nunca devolve a chave, o e-mail da conta nem qualquer outro dado de credencial (RN-M07).
/// </summary>
public record ClaudeCodeStatusResponse(bool Installed, string? Version, ClaudeAccessMode AccessMode, bool Ready, string? Message);

public record ClaudeModelTestResponse(bool Accepted, string? EffectiveModel, string Message);
