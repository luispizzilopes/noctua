using ExtendFile.Noctua.Domain.Modules.Claude.Enums;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Requests.CreateModelProfile;

/// <param name="Provider">Ausente ou nulo: "anthropic" (o único suportado na versão inicial, RN-M08).</param>
/// <param name="Effort">Baixo, médio ou alto; nulo deixa o esforço por conta do Claude Code.</param>
/// <param name="MaxTurns">Ausente ou nulo: 30.</param>
/// <param name="FallbackModel">Usado quando o principal estiver indisponível (RN-M04); precisa ser diferente do principal.</param>
public record CreateModelProfileRequest(
    string Name,
    string Model,
    string? Provider = null,
    ClaudeEffort? Effort = null,
    int? MaxTurns = null,
    string? FallbackModel = null);
