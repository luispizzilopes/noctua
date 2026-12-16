using ExtendFile.Noctua.Domain.Modules.Claude.Enums;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Requests.UpdateModelProfile;

/// <summary>Documento completo: esforço e reserva ausentes são removidos.</summary>
/// <param name="Provider">Ausente ou nulo: "anthropic".</param>
/// <param name="MaxTurns">Ausente ou nulo: 30.</param>
public record UpdateModelProfileRequest(
    string Name,
    string Model,
    string? Provider = null,
    ClaudeEffort? Effort = null,
    int? MaxTurns = null,
    string? FallbackModel = null);
