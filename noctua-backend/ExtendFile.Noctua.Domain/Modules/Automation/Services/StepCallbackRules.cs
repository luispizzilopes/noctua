using System.Text.RegularExpressions;
using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

/// <summary>Regras estruturais da etapa de callback, usadas ao salvar a automação (RN-H29 a RN-H35).</summary>
public static class StepCallbackRules
{
    private static readonly Regex FieldPath = new(@"^(corpo|cabecalhos|query)(\.[A-Za-z0-9_\-]+)*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex HeaderName = new(@"^[!#$%&'*+\-.^_`|~0-9A-Za-z]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private static readonly Regex SecretName = new(@"^[A-Z][A-Z0-9_]*$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <param name="declared">Campos de retorno declarados na etapa; com algum declarado, uma condição sobre <c>corpo.x</c> só vale se <c>x</c> for um deles.</param>
    public static StepCallback Validate(StepCallback source, string path, List<Error> errors, IReadOnlyList<ReturnField>? declared = null)
    {
        var request = HttpStepRules.Validate(source.Request ?? new StepHttp(HttpVerb.Post, string.Empty, [], []), $"{path}.request", errors);

        if (source.DeadlineMinutes < 1)
            errors.Add(AutomationErrors.Invalid($"{path}.deadlineMinutes", "O prazo deve ser de pelo menos 1 minuto."));
        else if (source.DeadlineMinutes > StepCallback.MaxDeadlineMinutes)
            errors.Add(AutomationErrors.Invalid($"{path}.deadlineMinutes", "O prazo máximo é de 30 dias."));

        if (!Enum.IsDefined(source.OnExpire))
            errors.Add(AutomationErrors.Invalid($"{path}.onExpire", "A ação ao vencer deve ser expirar ou seguir."));

        if (source.MaxExtensions is < 0 or > StepCallback.MaxExtensionsLimit)
            errors.Add(AutomationErrors.Invalid($"{path}.maxExtensions", $"O limite de prorrogações deve estar entre 0 e {StepCallback.MaxExtensionsLimit}."));

        var failure = Conditions(source.Failure, $"{path}.failure", errors, declared);

        CallbackSender? sender = null;
        if (source.Sender is { } s)
        {
            var header = s.Header?.Trim() ?? string.Empty;
            var secret = s.SecretName?.Trim() ?? string.Empty;

            if (!Enum.IsDefined(s.Kind))
                errors.Add(AutomationErrors.Invalid($"{path}.sender.kind", "A validação do remetente deve ser segredo compartilhado ou assinatura HMAC-SHA256."));
            if (!HeaderName.IsMatch(header))
                errors.Add(AutomationErrors.Invalid($"{path}.sender.header", "Informe o nome do header que o remetente envia."));
            if (!SecretName.IsMatch(secret))
                errors.Add(AutomationErrors.Invalid($"{path}.sender.secretName", "Informe o NOME de um segredo do cofre (em maiúsculas), nunca o valor."));

            sender = new CallbackSender(s.Kind, header, secret);
        }

        return new StepCallback(request, source.DeadlineMinutes, source.OnExpire, source.MaxExtensions, failure, sender, source.StoreBody);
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
                errors.Add(AutomationErrors.Invalid(at, "A condição de falha do callback aceita só campos do que foi recebido, sem pergunta em linguagem natural."));
                continue;
            }

            if (condition.Kind != ConditionKind.Field)
            {
                errors.Add(AutomationErrors.Invalid(at, "Use uma condição sobre um campo do que foi recebido."));
                continue;
            }

            var field = condition.Field?.Trim() ?? string.Empty;
            if (!FieldPath.IsMatch(field))
                errors.Add(AutomationErrors.Invalid(at, "O campo deve ser corpo.campo, cabecalhos.nome ou query.nome."));
            else if (declared is { Count: > 0 } && field.StartsWith("corpo.", StringComparison.Ordinal) && !declared.Any(f => f.Name == field.Split('.')[1]))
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
