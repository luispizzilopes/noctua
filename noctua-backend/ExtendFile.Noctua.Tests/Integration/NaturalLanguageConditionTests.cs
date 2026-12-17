using ExtendFile.Noctua.Application.Modules.Execution.Conditions;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Execution.Services.Conditions;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Pergunta em linguagem natural respondida pelo CLI falso (fixtures SIM, NAO e ambígua); nunca o Claude de verdade.</summary>
public class NaturalLanguageConditionTests : IDisposable
{
    private const string Question = "a pesquisa encontrou alguma feature que o Kerdos ainda não tem?";
    private static readonly StepResultView Result = new(StatusConditionValue.Success, new StepOutput("Achei duas features.", """{"features":["Exportar CSV"]}"""));

    private RunEngineKit? _kit;

    public void Dispose() => _kit?.Dispose();

    private async Task<RunEngineKit> StartAsync(params string[] fixtures)
    {
        _kit = await CreatePipelineAsync(new PipelineOptions { Claude = new FakeClaudeOptions { Fixtures = fixtures } });
        return _kit;
    }

    private static Task<T> InScope<T>(RunEngineKit kit, Func<IServiceProvider, Task<T>> action) => kit.WithScopeAsync(action);

    private static Task<ConditionOutcome> AskAsync(RunEngineKit kit)
        => InScope(kit, sp => sp.GetServices<IConditionEvaluator>()
            .Single(e => e.Kind == ConditionKind.NaturalLanguage)
            .EvaluateAsync(Condition.Ask(Question), Result, CancellationToken.None));

    [Theory]
    [InlineData("SIM", true)]
    [InlineData("Sim.", true)]
    [InlineData("  **Sim**, porque achou", true)]
    [InlineData("sim", true)]
    [InlineData("NAO", false)]
    [InlineData("Não.", false)]
    [InlineData("nao", false)]
    [InlineData("\"não\"", false)]
    [InlineData("Talvez", null)]
    [InlineData("Depende", null)]
    [InlineData("", null)]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    [InlineData("Simplesmente não sei", null)]
    public void Parses_only_a_clear_yes_or_no(string? text, bool? expected)
        => Assert.Equal(expected, NaturalLanguageConditionEvaluator.ParseAnswer(text));

    [Fact]
    public async Task A_yes_answer_makes_the_condition_true_and_the_claude_gets_the_question_and_the_result()
    {
        if (!FakeClaude.IsSupported) return;
        var kit = await StartAsync("condicao-sim.jsonl");

        var outcome = await AskAsync(kit);

        Assert.True(outcome.Result);
        Assert.Equal(1, kit.Claude!.CallCount);
        var sent = kit.Claude.StandardInput;
        Assert.Contains(Question, sent);
        Assert.Contains("Achei duas features.", sent);
        Assert.Contains("Exportar CSV", sent);
        Assert.Equal(200, outcome.Usage!.InputTokens);
    }

    [Fact]
    public async Task A_no_answer_makes_the_condition_false()
    {
        if (!FakeClaude.IsSupported) return;
        var kit = await StartAsync("condicao-nao.jsonl");

        var outcome = await AskAsync(kit);

        Assert.False(outcome.Result);
        Assert.Equal(1, kit.Claude!.CallCount);
    }

    [Fact]
    public async Task One_turn_no_tools_and_the_default_profile_model()
    {
        if (!FakeClaude.IsSupported) return;
        var kit = await StartAsync("condicao-sim.jsonl");

        await AskAsync(kit);

        var args = kit.Claude!.Arguments;
        Assert.Equal("1", args[args.ToList().IndexOf("--max-turns") + 1]);
        Assert.Contains("--disallowedTools", args);
        foreach (var tool in new[] { "Bash", "Write", "Edit", "Read", "WebSearch", "WebFetch" })
            Assert.Contains(tool, args);
        Assert.DoesNotContain("--allowedTools", args);
        Assert.StartsWith("sonnet", args[args.ToList().IndexOf("--model") + 1]);   // o padrão inicial da instância
        Assert.DoesNotContain("--dangerously-skip-permissions", args);
    }

    [Fact]
    public async Task An_ambiguous_answer_is_asked_again_and_a_clear_one_then_wins()
    {
        if (!FakeClaude.IsSupported) return;
        var kit = await StartAsync("condicao-ambigua.jsonl", "condicao-sim.jsonl");

        var outcome = await AskAsync(kit);

        Assert.True(outcome.Result);
        Assert.Equal(2, kit.Claude!.CallCount);
        Assert.Contains("não foi clara", kit.Claude.StandardInputOf(2));
        Assert.Equal(400, outcome.Usage!.InputTokens);   // o consumo das duas perguntas soma
    }

    [Fact]
    public async Task Still_ambiguous_after_two_attempts_is_false_with_the_reason()
    {
        if (!FakeClaude.IsSupported) return;
        var kit = await StartAsync("condicao-ambigua.jsonl");

        var outcome = await AskAsync(kit);

        Assert.False(outcome.Result);
        Assert.Equal(2, kit.Claude!.CallCount);
        Assert.Contains("ambígua", outcome.Reason);
        Assert.Contains("talvez", outcome.Reason);
    }

    // ---------- avaliação preguiçosa

    private static StepDocument StepWith(params LinkDocument[] links) => new("pesquisa", "Pesquisa", "x", ActionType.Free, Links: links);

    [Fact]
    public async Task Evaluation_stops_at_the_first_true_link_so_the_claude_is_not_called_needlessly()
    {
        if (!FakeClaude.IsSupported) return;
        var kit = await StartAsync("condicao-sim.jsonl");
        var step = StepWith(
            new LinkDocument("a", Condition.Ask("primeira?")),
            new LinkDocument("b", Condition.Ask("segunda?")),
            new LinkDocument("c", Condition.Ask("terceira?")),
            new LinkDocument("d", Condition.Otherwise));

        var batch = await InScope(kit, sp => sp.GetRequiredService<ConditionEvaluationService>().EvaluateAsync(step, Result, CancellationToken.None));

        Assert.Equal(1, kit.Claude!.CallCount);
        var record = Assert.Single(batch.Records);
        Assert.Equal((0, true), (record.LinkIndex, record.Result));
    }

    [Fact]
    public async Task False_conditions_are_all_evaluated_in_order_and_otherwise_is_never_asked()
    {
        if (!FakeClaude.IsSupported) return;
        var kit = await StartAsync("condicao-nao.jsonl");
        var step = StepWith(
            new LinkDocument("a", Condition.Ask("primeira?")),
            new LinkDocument("b", Condition.OnField("features", ConditionOperator.IsEmpty, "")),
            new LinkDocument("c", Condition.Ask("terceira?")),
            new LinkDocument("d", Condition.Otherwise));

        var batch = await InScope(kit, sp => sp.GetRequiredService<ConditionEvaluationService>().EvaluateAsync(step, Result, CancellationToken.None));

        Assert.Equal(2, kit.Claude!.CallCount);   // só as duas perguntas; a condição por campo não chama o Claude
        Assert.Equal([0, 1, 2], batch.Records.Select(r => r.LinkIndex));
        Assert.All(batch.Records, r => Assert.False(r.Result));
        Assert.Equal(400, batch.Usage!.InputTokens);
    }

    [Fact]
    public async Task Deterministic_conditions_never_call_the_claude()
    {
        if (!FakeClaude.IsSupported) return;
        var kit = await StartAsync("condicao-sim.jsonl");
        var step = StepWith(
            new LinkDocument("a", Condition.OnStatus(StatusConditionValue.Failure)),
            new LinkDocument("b", Condition.OnField("features", ConditionOperator.Contains, "csv")));

        var batch = await InScope(kit, sp => sp.GetRequiredService<ConditionEvaluationService>().EvaluateAsync(step, Result, CancellationToken.None));

        Assert.Equal(0, kit.Claude!.CallCount);
        Assert.Equal([false, true], batch.Records.Select(r => r.Result));
        Assert.Null(batch.Usage);
    }
}
