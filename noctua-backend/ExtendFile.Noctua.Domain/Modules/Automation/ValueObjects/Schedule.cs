using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>
/// Agenda de um gatilho (Gatilhos e agendamentos). Só os campos do <paramref name="Type"/> valem; os demais ficam
/// nulos depois da normalização feita por <see cref="Services.TriggerValidator"/>. O cálculo das próximas
/// ocorrências é de <c>add-trigger-scheduling</c>.
/// </summary>
/// <param name="EveryMinutes">Intervalo: a cada X minutos (a interface converte horas e dias).</param>
/// <param name="WindowStart">Intervalo: início da janela diária "HH:mm" (junto com <paramref name="WindowEnd"/>).</param>
/// <param name="DaysOfWeek">Intervalo ou horários fixos: dias da semana; vazio = todos.</param>
/// <param name="Times">Horários fixos: "HH:mm", ao menos um.</param>
/// <param name="DaysOfMonth">Horários fixos: dias do mês (1–31); vazio = todos. Não combina com <paramref name="DaysOfWeek"/>.</param>
/// <param name="RunAtUtc">Data única: o instante da execução.</param>
/// <param name="CronExpression">Expressão avançada de cinco campos (minuto hora dia-do-mês mês dia-da-semana).</param>
/// <param name="SourceAutomationId">Encadeado: a automação cujo término dispara esta.</param>
/// <param name="ChainCondition">Encadeado: condição opcional sobre o resultado da automação de origem.</param>
public sealed record Schedule(
    TriggerType Type,
    int? EveryMinutes = null,
    string? WindowStart = null,
    string? WindowEnd = null,
    IReadOnlyList<DayOfWeek>? DaysOfWeek = null,
    IReadOnlyList<string>? Times = null,
    IReadOnlyList<int>? DaysOfMonth = null,
    DateTime? RunAtUtc = null,
    string? CronExpression = null,
    Guid? SourceAutomationId = null,
    Condition? ChainCondition = null);
