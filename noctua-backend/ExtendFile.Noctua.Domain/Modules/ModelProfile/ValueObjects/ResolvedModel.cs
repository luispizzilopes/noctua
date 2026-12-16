using ModelProfileAggregate = ExtendFile.Noctua.Domain.Modules.ModelProfile.Aggregates.ModelProfile;

namespace ExtendFile.Noctua.Domain.Modules.ModelProfile.ValueObjects;

/// <summary>
/// Resultado da resolução do perfil de uma etapa.
/// </summary>
/// <param name="Profile">Perfil escolhido pela precedência (de onde vêm esforço e limite de turnos).</param>
/// <param name="Model">Modelo a usar primeiro.</param>
/// <param name="Fallback">Reserva para quando o modelo falhar por indisponibilidade ou limite (RN-M04); nulo se não houver.</param>
/// <param name="Warning">Aviso a registrar quando o modelo do perfil não é mais aceito (RN-M05); nulo caso contrário.</param>
public sealed record ResolvedModel(ModelProfileAggregate Profile, string Model, string? Fallback, string? Warning);
