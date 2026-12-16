using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ModelProfileAggregate = ExtendFile.Noctua.Domain.Modules.ModelProfile.Aggregates.ModelProfile;

namespace ExtendFile.Noctua.Application.Modules.ModelProfile.Responses;

public record ModelProfileResponse(
    Guid Id,
    string Name,
    string Provider,
    string Model,
    ClaudeEffort? Effort,
    int MaxTurns,
    string? FallbackModel,
    bool IsDefault,
    DateTime CreatedAtUtc,
    DateTime UpdatedAtUtc)
{
    public static ModelProfileResponse From(ModelProfileAggregate profile, bool isDefault) => new(
        profile.Id,
        profile.Name,
        profile.Provider,
        profile.Model,
        profile.Effort,
        profile.MaxTurns,
        profile.FallbackModel,
        isDefault,
        profile.CreatedAtUtc,
        profile.UpdatedAtUtc);
}
