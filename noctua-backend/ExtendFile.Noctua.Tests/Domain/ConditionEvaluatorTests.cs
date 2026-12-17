using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Services.Conditions;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;

namespace ExtendFile.Noctua.Tests.Domain;

public class ConditionEvaluatorTests
{
    private static StepOutput Out(string fields, string summary = "resumo da etapa") => new(summary, fields);

    private static bool Field(string json, string field, ConditionOperator op, string value = "")
        => FieldConditionEvaluator.Evaluate(Condition.OnField(field, op, value), Out(json));

    // ---------- status

    [Theory]
    [InlineData(StatusConditionValue.Success, StatusConditionValue.Success, true)]
    [InlineData(StatusConditionValue.Success, StatusConditionValue.Failure, false)]
    [InlineData(StatusConditionValue.Failure, StatusConditionValue.Failure, true)]
    [InlineData(StatusConditionValue.NothingFound, StatusConditionValue.NothingFound, true)]
    [InlineData(StatusConditionValue.NothingFound, StatusConditionValue.Success, false)]
    public async Task Status_condition_compares_with_the_previous_step_status(StatusConditionValue wanted, StatusConditionValue actual, bool expected)
    {
        var outcome = await new StatusConditionEvaluator().EvaluateAsync(
            Condition.OnStatus(wanted), new StepResultView(actual, null), CancellationToken.None);

        Assert.Equal(expected, outcome.Result);
    }

    // ---------- campo: número

    [Theory]
    [InlineData(ConditionOperator.Equals, "7", true)]
    [InlineData(ConditionOperator.Equals, "7.0", true)]
    [InlineData(ConditionOperator.Equals, "8", false)]
    [InlineData(ConditionOperator.NotEquals, "8", true)]
    [InlineData(ConditionOperator.NotEquals, "7", false)]
    [InlineData(ConditionOperator.GreaterThan, "6", true)]
    [InlineData(ConditionOperator.GreaterThan, "7", false)]
    [InlineData(ConditionOperator.GreaterThanOrEqual, "7", true)]
    [InlineData(ConditionOperator.LessThan, "8", true)]
    [InlineData(ConditionOperator.LessThan, "7", false)]
    [InlineData(ConditionOperator.LessThanOrEqual, "7", true)]
    [InlineData(ConditionOperator.GreaterThanOrEqual, "7,5", false)]
    public void Numbers_compare_as_numbers(ConditionOperator op, string value, bool expected)
        => Assert.Equal(expected, Field("""{"relevancia":7}""", "relevancia", op, value));

    [Fact]
    public void Numbers_wider_than_text_comparison_would_allow_still_compare_numerically()
        => Assert.True(Field("""{"n":10}""", "n", ConditionOperator.GreaterThan, "9"));   // "10" < "9" como texto

    [Fact]
    public void Ordering_operators_are_false_when_a_side_is_not_a_number()
    {
        Assert.False(Field("""{"n":"alta"}""", "n", ConditionOperator.GreaterThan, "1"));
        Assert.False(Field("""{"n":5}""", "n", ConditionOperator.LessThan, "muito"));
    }

    // ---------- campo: texto, booleano, lista

    [Theory]
    [InlineData(ConditionOperator.Equals, "ALTA", true)]
    [InlineData(ConditionOperator.Equals, " alta ", true)]
    [InlineData(ConditionOperator.Equals, "baixa", false)]
    [InlineData(ConditionOperator.NotEquals, "baixa", true)]
    [InlineData(ConditionOperator.Contains, "lt", true)]
    [InlineData(ConditionOperator.Contains, "xyz", false)]
    public void Text_compares_ignoring_case_and_spaces(ConditionOperator op, string value, bool expected)
        => Assert.Equal(expected, Field("""{"prioridade":"alta"}""", "prioridade", op, value));

    [Fact]
    public void Booleans_compare_as_true_and_false()
    {
        Assert.True(Field("""{"ok":true}""", "ok", ConditionOperator.Equals, "true"));
        Assert.False(Field("""{"ok":false}""", "ok", ConditionOperator.Equals, "true"));
        Assert.True(Field("""{"ok":false}""", "ok", ConditionOperator.NotEquals, "true"));
    }

    [Fact]
    public void Contains_on_a_list_looks_inside_the_items()
    {
        const string json = """{"features":["Exportar CSV","Modo escuro"]}""";

        Assert.True(Field(json, "features", ConditionOperator.Contains, "escuro"));
        Assert.False(Field(json, "features", ConditionOperator.Contains, "importar"));
    }

    [Fact]
    public void A_whole_list_is_not_equal_to_a_value()
        => Assert.False(Field("""{"features":["a"]}""", "features", ConditionOperator.Equals, "a"));

    // ---------- vazio / não vazio

    [Theory]
    [InlineData("""{"x":""}""", true)]
    [InlineData("""{"x":"  "}""", true)]
    [InlineData("""{"x":[]}""", true)]
    [InlineData("""{"x":null}""", true)]
    [InlineData("""{}""", true)]
    [InlineData("""{"x":"a"}""", false)]
    [InlineData("""{"x":["a"]}""", false)]
    [InlineData("""{"x":0}""", false)]
    [InlineData("""{"x":false}""", false)]
    public void Empty_and_not_empty_cover_every_type(string json, bool empty)
    {
        Assert.Equal(empty, Field(json, "x", ConditionOperator.IsEmpty));
        Assert.Equal(!empty, Field(json, "x", ConditionOperator.IsNotEmpty));
    }

    [Fact]
    public void A_missing_field_or_a_failed_step_is_empty_and_never_satisfies_the_other_operators()
    {
        Assert.True(Field("{}", "x", ConditionOperator.IsEmpty));
        Assert.False(Field("{}", "x", ConditionOperator.Equals, "1"));
        Assert.False(Field("{}", "x", ConditionOperator.NotEquals, "1"));
        Assert.True(FieldConditionEvaluator.Evaluate(Condition.OnField("x", ConditionOperator.IsEmpty, ""), null));
        Assert.False(FieldConditionEvaluator.Evaluate(Condition.OnField("x", ConditionOperator.GreaterThan, "1"), null));
    }

    [Fact]
    public void The_summary_can_be_tested_like_a_field_and_corrupted_fields_count_as_missing()
    {
        Assert.True(FieldConditionEvaluator.Evaluate(Condition.OnField("resumo", ConditionOperator.Contains, "etapa"), Out("{}")));
        Assert.True(FieldConditionEvaluator.Evaluate(Condition.OnField("x", ConditionOperator.IsEmpty, ""), Out("não é json")));
    }

    [Fact]
    public void Empty_operators_do_not_need_a_value_to_be_valid()
    {
        Assert.Empty(Condition.OnField("x", ConditionOperator.IsEmpty, "").Validate("c", allowOtherwise: true));
        Assert.NotEmpty(Condition.OnField("x", ConditionOperator.Equals, "").Validate("c", allowOtherwise: true));
    }
}
