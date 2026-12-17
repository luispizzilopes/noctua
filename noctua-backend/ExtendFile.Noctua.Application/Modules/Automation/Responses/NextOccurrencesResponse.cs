namespace ExtendFile.Noctua.Application.Modules.Automation.Responses;

/// <param name="AtUtc">O instante da execução, em UTC.</param>
/// <param name="LocalAt">O mesmo instante com o deslocamento do fuso usado (já com horário de verão).</param>
/// <param name="TimeZoneId">O fuso em que a agenda foi calculada: o do gatilho ou o da instância.</param>
public record OccurrenceResponse(DateTime AtUtc, DateTimeOffset LocalAt, string TimeZoneId, Guid TriggerId);

/// <summary>As próximas execuções de uma automação, de todos os gatilhos, em ordem e sem repetir o mesmo instante (RN-G02).</summary>
public record NextOccurrencesResponse(Guid AutomationId, string TimeZoneId, IReadOnlyList<OccurrenceResponse> Occurrences);
