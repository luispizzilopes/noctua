using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>
/// Condição de uma ligação (RN-S05, RN-S15) ou de um gatilho encadeado: status do resultado, campo do retorno com
/// operador, pergunta em linguagem natural ou "caso contrário". A avaliação é de <c>add-cascade-flow</c>.
/// </summary>
public sealed record Condition(
    ConditionKind Kind,
    StatusConditionValue? Status = null,
    string? Field = null,
    ConditionOperator? Operator = null,
    string? Value = null,
    string? Question = null)
{
    public static Condition OnStatus(StatusConditionValue status) => new(ConditionKind.Status, Status: status);

    public static Condition OnField(string field, ConditionOperator op, string value)
        => new(ConditionKind.Field, Field: field, Operator: op, Value: value);

    public static Condition Ask(string question) => new(ConditionKind.NaturalLanguage, Question: question);

    public static Condition Otherwise { get; } = new(ConditionKind.Otherwise);

    /// <summary>Confere a forma da condição (sem olhar o grafo); devolve os problemas com o caminho do campo.</summary>
    public List<Error> Validate(string path, bool allowOtherwise)
    {
        var errors = new List<Error>();

        switch (Kind)
        {
            case ConditionKind.Status:
                if (Status is not { } status || !Enum.IsDefined(status))
                    errors.Add(AutomationErrors.Invalid(path, "Informe o status da condição (sucesso, falha ou nada encontrado)."));
                break;

            case ConditionKind.Field:
                if (!Variable.IsValidName(Field))
                    errors.Add(AutomationErrors.Invalid(path, "Informe o campo do retorno usado na condição."));
                if (Operator is not { } op || !Enum.IsDefined(op))
                    errors.Add(AutomationErrors.Invalid(path, "Informe o operador da condição."));
                if (Operator is not (ConditionOperator.IsEmpty or ConditionOperator.IsNotEmpty)
                    && (string.IsNullOrWhiteSpace(Value) || Value.Length > Defaults.ConditionValueMaxLength))
                    errors.Add(AutomationErrors.Invalid(path, $"Informe o valor da condição (até {Defaults.ConditionValueMaxLength} caracteres)."));
                break;

            case ConditionKind.NaturalLanguage:
                if (string.IsNullOrWhiteSpace(Question) || Question.Length > Defaults.QuestionMaxLength)
                    errors.Add(AutomationErrors.Invalid(path, $"Escreva a pergunta da condição (até {Defaults.QuestionMaxLength} caracteres)."));
                break;

            case ConditionKind.Otherwise:
                if (!allowOtherwise)
                    errors.Add(AutomationErrors.Invalid(path, "\"Caso contrário\" só existe nas saídas de uma etapa."));
                break;

            default:
                errors.Add(AutomationErrors.Invalid(path, "O tipo da condição é inválido."));
                break;
        }

        return errors;
    }
}
