using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Settings.Aggregates;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

/// <summary>Gatilho já validado e normalizado (só os campos do tipo), pronto para virar entidade.</summary>
public sealed record TriggerSpec(Schedule Schedule, DateTime? StartsAtUtc, DateTime? EndsAtUtc, int? MaxRuns, string? TimeZoneId);

/// <summary>Validação dos seis tipos de gatilho (RN-G01, RN-G03, RN-G04, RN-S11); o cálculo das ocorrências é de outra mudança.</summary>
public static class TriggerValidator
{
    /// <param name="previousRunAtUtc">
    /// Data única já guardada neste gatilho: se continua a mesma, não é exigido que seja futura (editar outra coisa
    /// da automação não pode falhar por causa de um gatilho que já disparou).
    /// </param>
    public static ErrorOr<TriggerSpec> Validate(
        TriggerDocument document, string path, AuthoringRules rules, Guid automationId, DateTime? previousRunAtUtc)
    {
        var errors = new List<Error>();
        var schedule = document.Schedule;

        if (schedule is null || !Enum.IsDefined(schedule.Type))
            return AutomationErrors.Invalid($"{path}.schedule.type", "O tipo do gatilho é inválido.");

        var normalized = schedule.Type switch
        {
            TriggerType.Interval => ValidateInterval(schedule, path, rules, errors),
            TriggerType.FixedTimes => ValidateFixedTimes(schedule, path, errors),
            TriggerType.OneTime => ValidateOneTime(schedule, path, rules, previousRunAtUtc, errors),
            TriggerType.Cron => ValidateCron(schedule, path, errors),
            TriggerType.Chained => ValidateChained(schedule, path, automationId, errors),
            _ => new Schedule(TriggerType.Manual)
        };

        if (document.StartsAtUtc is { } start && document.EndsAtUtc is { } end && end <= start)
            errors.Add(AutomationErrors.Invalid($"{path}.endsAtUtc", "A data de fim deve ser depois da data de início."));
        if (document.MaxRuns is < 1 or > Defaults.MaxRunsLimit)
            errors.Add(AutomationErrors.Invalid($"{path}.maxRuns", "O número máximo de execuções deve ser de pelo menos 1."));

        var timeZone = string.IsNullOrWhiteSpace(document.TimeZoneId) ? null : document.TimeZoneId.Trim();
        if (timeZone is not null && !InstanceSettings.IsValidTimeZone(timeZone))
            errors.Add(AutomationErrors.Invalid($"{path}.timeZoneId", "Fuso horário inválido: informe um identificador IANA, como America/Sao_Paulo."));

        return errors.Count > 0
            ? errors
            : new TriggerSpec(normalized, document.StartsAtUtc is null ? null : AsUtc(document.StartsAtUtc.Value),
                document.EndsAtUtc is null ? null : AsUtc(document.EndsAtUtc.Value), document.MaxRuns, timeZone);
    }

    /// <summary>Incoerências de um gatilho já guardado que só aparecem com o tempo, conferidas na ativação (RN-A05).</summary>
    public static List<Error> CheckCoherence(Entities.Trigger trigger, string path, AuthoringRules rules)
    {
        var errors = new List<Error>();
        var schedule = trigger.Schedule;

        if (trigger.EndsAtUtc is { } end && end <= rules.NowUtc)
            errors.Add(AutomationErrors.ActivationProblem($"{path}.endsAtUtc", "A vigência do gatilho já terminou."));

        switch (schedule.Type)
        {
            case TriggerType.OneTime when schedule.RunAtUtc is not { } at || at <= rules.NowUtc:
                errors.Add(AutomationErrors.ActivationProblem($"{path}.schedule.runAtUtc", "A data única do gatilho já passou."));
                break;
            case TriggerType.Interval when schedule.EveryMinutes is { } minutes && minutes < rules.MinIntervalMinutes:
                errors.Add(AutomationErrors.ActivationProblem($"{path}.schedule.everyMinutes",
                    $"O intervalo é menor que o mínimo atual de {rules.MinIntervalMinutes} minutos (RN-G03)."));
                break;
            case TriggerType.Chained when schedule.SourceAutomationId is { } source && !rules.ChainGraph.ContainsKey(source):
                errors.Add(AutomationErrors.ActivationProblem($"{path}.schedule.sourceAutomationId",
                    "A automação de origem do gatilho encadeado não existe ou está arquivada."));
                break;
        }

        return errors;
    }

    private static Schedule ValidateInterval(Schedule s, string path, AuthoringRules rules, List<Error> errors)
    {
        var p = $"{path}.schedule";
        if (s.EveryMinutes is not { } minutes)
            errors.Add(AutomationErrors.Invalid($"{p}.everyMinutes", "Informe o intervalo do gatilho."));
        else if (minutes < rules.MinIntervalMinutes)
            errors.Add(AutomationErrors.Invalid($"{p}.everyMinutes", $"O intervalo mínimo permitido é de {rules.MinIntervalMinutes} minutos (RN-G03)."));
        else if (minutes > Defaults.MaxIntervalMinutes)
            errors.Add(AutomationErrors.Invalid($"{p}.everyMinutes", "O intervalo é grande demais."));

        var hasStart = !string.IsNullOrWhiteSpace(s.WindowStart);
        var hasEnd = !string.IsNullOrWhiteSpace(s.WindowEnd);
        if (hasStart != hasEnd)
            errors.Add(AutomationErrors.Invalid($"{p}.windowStart", "Informe o início e o fim da janela de horário, ou nenhum dos dois."));
        else if (hasStart && (!ClockTime.IsValid(s.WindowStart) || !ClockTime.IsValid(s.WindowEnd)))
            errors.Add(AutomationErrors.Invalid($"{p}.windowStart", "A janela de horário deve estar no formato HH:mm."));
        else if (hasStart && s.WindowStart!.Trim() == s.WindowEnd!.Trim())
            errors.Add(AutomationErrors.Invalid($"{p}.windowStart", "O início e o fim da janela devem ser diferentes."));

        return new Schedule(TriggerType.Interval, EveryMinutes: s.EveryMinutes,
            WindowStart: hasStart ? s.WindowStart!.Trim() : null, WindowEnd: hasEnd ? s.WindowEnd!.Trim() : null,
            DaysOfWeek: DistinctDays(s.DaysOfWeek));
    }

    private static Schedule ValidateFixedTimes(Schedule s, string path, List<Error> errors)
    {
        var p = $"{path}.schedule";
        var times = (s.Times ?? []).Select(t => t?.Trim() ?? string.Empty).ToList();
        if (times.Count == 0)
            errors.Add(AutomationErrors.Invalid($"{p}.times", "Informe ao menos um horário."));
        else if (times.Any(t => !ClockTime.IsValid(t)))
            errors.Add(AutomationErrors.Invalid($"{p}.times", "Os horários devem estar no formato HH:mm."));
        else if (times.Distinct().Count() != times.Count)
            errors.Add(AutomationErrors.Invalid($"{p}.times", "Há horários repetidos."));

        var daysOfMonth = (s.DaysOfMonth ?? []).Distinct().Order().ToList();
        if (daysOfMonth.Any(d => d is < 1 or > 31))
            errors.Add(AutomationErrors.Invalid($"{p}.daysOfMonth", "Os dias do mês devem estar entre 1 e 31."));
        if (daysOfMonth.Count > 0 && (s.DaysOfWeek?.Count ?? 0) > 0)
            errors.Add(AutomationErrors.Invalid($"{p}.daysOfMonth", "Use dias da semana ou dias do mês, não os dois."));

        return new Schedule(TriggerType.FixedTimes, Times: times.OrderBy(t => t, StringComparer.Ordinal).ToList(),
            DaysOfWeek: DistinctDays(s.DaysOfWeek), DaysOfMonth: daysOfMonth.Count == 0 ? null : daysOfMonth);
    }

    private static Schedule ValidateOneTime(Schedule s, string path, AuthoringRules rules, DateTime? previousRunAtUtc, List<Error> errors)
    {
        var p = $"{path}.schedule.runAtUtc";
        if (s.RunAtUtc is not { } runAt)
        {
            errors.Add(AutomationErrors.Invalid(p, "Informe a data e a hora da execução."));
            return new Schedule(TriggerType.OneTime);
        }

        var utc = AsUtc(runAt);
        var unchanged = previousRunAtUtc is { } previous && previous == utc;
        if (utc <= rules.NowUtc && !unchanged)
            errors.Add(AutomationErrors.Invalid(p, "A data única deve ser no futuro."));

        return new Schedule(TriggerType.OneTime, RunAtUtc: utc);
    }

    private static Schedule ValidateCron(Schedule s, string path, List<Error> errors)
    {
        var expression = s.CronExpression?.Trim();
        if (!CronExpression.IsValid(expression))
            errors.Add(AutomationErrors.Invalid($"{path}.schedule.cronExpression", "A expressão cron é inválida: use cinco campos (minuto hora dia-do-mês mês dia-da-semana)."));

        return new Schedule(TriggerType.Cron, CronExpression: expression is null ? null : string.Join(' ', expression.Split(' ', StringSplitOptions.RemoveEmptyEntries)));
    }

    private static Schedule ValidateChained(Schedule s, string path, Guid automationId, List<Error> errors)
    {
        var p = $"{path}.schedule";
        if (s.SourceAutomationId is not { } source || source == Guid.Empty)
            errors.Add(AutomationErrors.Invalid($"{p}.sourceAutomationId", "Informe a automação de origem."));
        else if (source == automationId)
            errors.Add(AutomationErrors.Invalid($"{p}.sourceAutomationId", "Uma automação não pode disparar a si mesma."));

        if (s.ChainCondition is { } condition)
            errors.AddRange(condition.Validate($"{p}.chainCondition", allowOtherwise: false));

        return new Schedule(TriggerType.Chained, SourceAutomationId: s.SourceAutomationId, ChainCondition: s.ChainCondition);
    }

    private static List<DayOfWeek>? DistinctDays(IReadOnlyList<DayOfWeek>? days)
    {
        var distinct = (days ?? []).Distinct().Order().ToList();
        return distinct.Count == 0 ? null : distinct;
    }

    private static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
