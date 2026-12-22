using System.Text.RegularExpressions;
using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

/// <summary>Regras estruturais da etapa de polling, usadas ao salvar a automação (RN-H17 a RN-H22).</summary>
public static class StepPollingRules
{
    private static readonly Regex FieldPath = new(@"^(status|(cabecalhos|corpo)(\.[A-Za-z0-9_\-]+)*)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex RequestMarker = new(@"\{requisicao\.", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <param name="declared">Campos de retorno declarados na etapa; com algum declarado, uma condição sobre <c>corpo.x</c> só vale se <c>x</c> for um deles
    /// (um caminho mal escrito deixaria a condição sempre falsa e gastaria o prazo inteiro, RN-H19).</param>
    public static StepPolling Validate(StepPolling source, string path, List<Error> errors, IReadOnlyList<ReturnField>? declared = null)
    {
        var initial = source.Initial is null ? null : HttpStepRules.Validate(source.Initial, $"{path}.initial", errors);
        var poll = HttpStepRules.Validate(source.Poll ?? new StepHttp(HttpVerb.Get, string.Empty, [], []), $"{path}.poll", errors);

        if (source.IntervalSeconds < StepPolling.MinIntervalSeconds)
            errors.Add(AutomationErrors.Invalid($"{path}.intervalSeconds", $"O intervalo mínimo é de {StepPolling.MinIntervalSeconds} segundos."));
        else if (source.IntervalSeconds > StepPolling.MaxIntervalSeconds)
            errors.Add(AutomationErrors.Invalid($"{path}.intervalSeconds", "O intervalo máximo é de 1 hora."));

        if (!Enum.IsDefined(source.Backoff))
            errors.Add(AutomationErrors.Invalid($"{path}.backoff", "O backoff deve ser fixo ou exponencial."));
        if (!Enum.IsDefined(source.OnExpire))
            errors.Add(AutomationErrors.Invalid($"{path}.onExpire", "A ação ao vencer deve ser expirar ou seguir."));

        if (source.DeadlineMinutes < 1)
            errors.Add(AutomationErrors.Invalid($"{path}.deadlineMinutes", "O prazo deve ser de pelo menos 1 minuto."));
        else if (source.DeadlineMinutes > StepPolling.MaxDeadlineMinutes)
            errors.Add(AutomationErrors.Invalid($"{path}.deadlineMinutes", "O prazo máximo é de 7 dias."));

        if (source.MaxAttempts < 1)
            errors.Add(AutomationErrors.Invalid($"{path}.maxAttempts", "O máximo de consultas deve ser de pelo menos 1."));
        else if (source.MaxAttempts > StepPolling.MaxMaxAttempts)
            errors.Add(AutomationErrors.Invalid($"{path}.maxAttempts", $"O máximo de consultas é {StepPolling.MaxMaxAttempts}."));

        if (source.MaxConsecutiveFailures is < 1 or > StepPolling.MaxMaxConsecutiveFailures)
            errors.Add(AutomationErrors.Invalid($"{path}.maxConsecutiveFailures", $"As falhas consecutivas toleradas devem estar entre 1 e {StepPolling.MaxMaxConsecutiveFailures}."));

        var success = Conditions(source.Success, $"{path}.success", errors, declared);
        var failure = Conditions(source.Failure, $"{path}.failure", errors, declared);

        // {requisicao.*} só existe na consulta, e só se há requisição inicial (RN-H17).
        if (initial is not null && initial.Texts().Any(RequestMarker.IsMatch))
            errors.Add(AutomationErrors.Invalid($"{path}.initial", "{requisicao.*} só vale na requisição de consulta."));
        if (initial is null && poll.Texts().Any(RequestMarker.IsMatch))
            errors.Add(AutomationErrors.Invalid($"{path}.poll", "A consulta usa {requisicao.*}, mas a etapa não tem requisição inicial."));

        return new StepPolling(initial, poll, success, failure, source.IntervalSeconds, source.Backoff, source.DeadlineMinutes,
            source.MaxAttempts, source.MaxConsecutiveFailures, source.OnExpire);
    }

    private static List<Condition> Conditions(IReadOnlyList<Condition>? conditions, string path, List<Error> errors, IReadOnlyList<ReturnField>? declared)
    {
        var clean = new List<Condition>();
        for (var i = 0; i < (conditions?.Count ?? 0); i++)
        {
            var condition = conditions![i];
            var at = $"{path}[{i}]";

            if (condition.Kind == ConditionKind.NaturalLanguage)
            {
                errors.Add(AutomationErrors.Invalid(at, "O polling aceita condições só sobre o status e os campos da resposta, sem pergunta em linguagem natural."));
                continue;
            }

            if (condition.Kind != ConditionKind.Field)
            {
                errors.Add(AutomationErrors.Invalid(at, "Use uma condição sobre o status ou um campo da resposta."));
                continue;
            }

            var field = condition.Field?.Trim() ?? string.Empty;
            if (!FieldPath.IsMatch(field))
                errors.Add(AutomationErrors.Invalid(at, "O campo deve ser status, cabecalhos.nome ou corpo.campo."));
            else if (declared is { Count: > 0 } && field.StartsWith("corpo.", StringComparison.Ordinal)
                     && !declared.Any(f => f.Name == field.Split('.')[1]))
                errors.Add(AutomationErrors.Invalid(at,
                    $"O campo \"{field}\" não está entre os campos de retorno declarados da etapa ({string.Join(", ", declared.Select(f => f.Name))}). Declare-o ou corrija o caminho."));
            if (condition.Operator is not { } op || !Enum.IsDefined(op))
                errors.Add(AutomationErrors.Invalid(at, "Informe o operador da condição."));
            else if (op is not (ConditionOperator.IsEmpty or ConditionOperator.IsNotEmpty)
                     && (string.IsNullOrWhiteSpace(condition.Value) || condition.Value.Length > Defaults.ConditionValueMaxLength))
                errors.Add(AutomationErrors.Invalid(at, $"Informe o valor da condição (até {Defaults.ConditionValueMaxLength} caracteres)."));

            clean.Add(condition with { Field = field });
        }

        return clean;
    }
}
