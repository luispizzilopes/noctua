using ExtendFile.Noctua.Domain.Modules.Claude.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Services.ClaudeCode;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Infrastructure;

public class StreamJsonParserTests
{
    private static (List<ClaudeEvent> Events, StreamJsonParser Parser) ParseFixture(string name)
    {
        var parser = new StreamJsonParser();
        var events = new List<ClaudeEvent>();
        foreach (var line in File.ReadAllLines(FakeClaude.FixturePath(name + ".jsonl")))
            events.AddRange(parser.Parse(line));
        return (events, parser);
    }

    private static List<ClaudeEvent> ParseLines(params string[] lines)
    {
        var parser = new StreamJsonParser();
        return lines.SelectMany(parser.Parse).ToList();
    }

    [Fact]
    public void A_successful_run_becomes_text_then_usage_then_result()
    {
        var (events, parser) = ParseFixture("sucesso");

        Assert.Collection(events,
            e => Assert.Equal("init", Assert.IsType<ClaudeRaw>(e).Subtype),
            e => Assert.Equal("Pesquisei e encontrei 2 itens relevantes.", Assert.IsType<ClaudeText>(e).Text),
            e => Assert.IsType<ClaudeUsage>(e),
            e => Assert.IsType<ClaudeResult>(e));

        var usage = events.OfType<ClaudeUsage>().Single();
        Assert.Equal("claude-sonnet-5-5", usage.Model);
        Assert.Equal(5230, usage.DurationMs);
        Assert.Equal(1200, usage.InputTokens);
        Assert.Equal(340, usage.OutputTokens);
        Assert.Equal(5000, usage.CacheReadTokens);
        Assert.Equal(800, usage.CacheCreationTokens);
        Assert.Equal(0.0123m, usage.CostUsd);
        Assert.Equal(2, usage.Turns);

        var result = events.OfType<ClaudeResult>().Single();
        Assert.False(result.IsError);
        Assert.Equal("Concluído: 2 itens encontrados.", result.Text);
        Assert.Equal("11111111-2222-3333-4444-555555555555", result.SessionId);
        Assert.True(parser.Evidence.SawResult);
        Assert.False(parser.Evidence.ResultIsError);
    }

    [Fact]
    public void Reading_a_file_emits_a_tool_use_with_the_path_before_the_final_result()
    {
        var (events, _) = ParseFixture("leitura-de-arquivos");

        var read = events.OfType<ClaudeToolUse>().First();
        Assert.Equal("Read", read.ToolName);
        Assert.Equal("docs/visao.md", read.Target);
        Assert.Equal("toolu_01", read.ToolUseId);
        Assert.Contains("\"file_path\"", read.InputJson);
        Assert.True(events.IndexOf(read) < events.IndexOf(events.OfType<ClaudeResult>().Single()));
    }

    [Fact]
    public void The_target_is_the_most_informative_argument_of_each_tool()
    {
        object Use(string id, string name, object input) => new { type = "tool_use", id, name, input };
        var line = System.Text.Json.JsonSerializer.Serialize(new
        {
            type = "assistant",
            message = new
            {
                role = "assistant",
                content = new[]
                {
                    Use("1", "Grep", new { pattern = "RN-A", path = "docs" }),
                    Use("2", "Bash", new { command = "dotnet test", description = "x" }),
                    Use("3", "WebFetch", new { url = "https://exemplo.com", prompt = "resuma" }),
                    Use("4", "WebSearch", new { query = "novidades" }),
                    Use("5", "LS", new { path = "/src" }),
                    Use("6", "Outra", new { numero = 3, texto = "primeiro texto" }),
                    Use("7", "SemInput", new { })
                }
            }
        });

        var events = ParseLines(line);

        Assert.Equal(
            new string?[] { "RN-A", "dotnet test", "https://exemplo.com", "novidades", "/src", "primeiro texto", null },
            events.OfType<ClaudeToolUse>().Select(t => t.Target));
    }

    [Fact]
    public void A_very_long_target_is_cut_with_an_ellipsis()
    {
        var command = new string('x', 3000);

        var tool = ParseLines($$$"""{"type":"assistant","message":{"content":[{"type":"tool_use","id":"1","name":"Bash","input":{"command":"{{{command}}}"}}]}}""")
            .OfType<ClaudeToolUse>().Single();

        Assert.Equal(2001, tool.Target!.Length);
        Assert.EndsWith("…", tool.Target);
    }

    [Fact]
    public void A_denied_tool_is_reported_in_real_time_and_not_repeated_by_the_final_list()
    {
        var (events, _) = ParseFixture("ferramenta-negada");

        var denials = events.OfType<ClaudeToolDenied>().ToList();
        Assert.Equal(2, denials.Count);
        Assert.Equal(new ClaudeToolDenied("Bash", "rm -rf build", "toolu_03"), denials[0]);
        Assert.Equal(new ClaudeToolDenied("Write", "/trabalho/saida.txt", "toolu_04"), denials[1]);

        // O primeiro vem do stream, logo depois da chamada; o segundo só está na lista final do resultado.
        var bashUse = events.OfType<ClaudeToolUse>().First();
        Assert.True(events.IndexOf(bashUse) < events.IndexOf(denials[0]));
        Assert.True(events.IndexOf(denials[0]) < events.IndexOf(events.OfType<ClaudeToolUse>().Last()));
        Assert.True(events.IndexOf(denials[1]) > events.IndexOf(events.OfType<ClaudeText>().Single()));
    }

    [Fact]
    public void A_permission_error_for_an_unknown_tool_call_uses_the_name_in_the_message()
    {
        var events = ParseLines("""{"type":"user","message":{"role":"user","content":[{"type":"tool_result","tool_use_id":"zzz","is_error":true,"content":[{"type":"text","text":"Claude requested permissions to use mcp__sheets__read_range, but you haven't granted it yet."}]}]}}""");

        Assert.Equal(new ClaudeToolDenied("mcp__sheets__read_range", null, "zzz"), Assert.Single(events));
    }

    [Fact]
    public void An_ordinary_tool_error_is_not_a_denial()
    {
        var events = ParseLines("""{"type":"user","message":{"role":"user","content":[{"type":"tool_result","tool_use_id":"1","is_error":true,"content":"File not found"}]}}""");

        Assert.IsType<ClaudeRaw>(Assert.Single(events));
    }

    [Fact]
    public void Lines_the_parser_does_not_know_become_raw_and_the_run_goes_on()
    {
        var (events, _) = ParseFixture("linha-desconhecida");

        var raws = events.OfType<ClaudeRaw>().ToList();
        Assert.Equal(5, raws.Count);
        Assert.Contains(raws, r => r is { Type: "system", Subtype: "hook_started" });
        Assert.Contains(raws, r => r is { Type: "system", Subtype: "init" });
        Assert.Contains(raws, r => r is { Type: "tipo_novo_do_futuro" });
        Assert.Contains(raws, r => r is { Type: null, Line: "isto não é json" });
        Assert.Contains(raws, r => r.Line == "[1, 2, 3]");
        // O que vem depois das linhas estranhas é lido normalmente; o bloco "thinking" é ignorado.
        Assert.Equal("Resposta depois de linhas estranhas.", events.OfType<ClaudeText>().Single().Text);
        Assert.False(events.OfType<ClaudeResult>().Single().IsError);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Blank_lines_produce_nothing(string? line)
    {
        Assert.Empty(new StreamJsonParser().Parse(line));
    }

    [Fact]
    public void The_real_unknown_model_output_yields_an_error_result_without_a_fake_answer_text()
    {
        var (events, parser) = ParseFixture("modelo-inexistente");

        Assert.Collection(events,
            e => Assert.Equal("init", Assert.IsType<ClaudeRaw>(e).Subtype),
            e => Assert.IsType<ClaudeUsage>(e),
            e => Assert.True(Assert.IsType<ClaudeResult>(e).IsError));
        Assert.Empty(events.OfType<ClaudeText>());   // a mensagem de erro de API não é resposta do modelo

        var evidence = parser.Evidence;
        Assert.Equal("model_not_found", evidence.AssistantError);
        Assert.Equal(404, evidence.ApiErrorStatus);
        Assert.Equal("api_error", evidence.TerminalReason);
        Assert.Equal("success", evidence.ResultSubtype);   // sim: o Claude Code diz "success" com is_error=true
        Assert.True(evidence.ResultIsError);
        Assert.Contains("issue with the selected model", evidence.ApiErrorText);
        Assert.Equal("modelo-que-nao-existe", evidence.InitModel);
        Assert.Equal("2.1.287", evidence.ClaudeVersion);
        Assert.Null(evidence.AssistantModel);   // "<synthetic>" não conta como modelo
    }

    [Fact]
    public void The_effective_model_is_the_one_that_spent_the_most_tokens()
    {
        var usage = ParseLines("""{"type":"result","is_error":false,"result":"x","duration_ms":10,"modelUsage":{"modelo-reserva":{"inputTokens":10,"outputTokens":5},"modelo-principal":{"inputTokens":900,"outputTokens":300}}}""")
            .OfType<ClaudeUsage>().Single();

        Assert.Equal("modelo-principal", usage.Model);
    }

    [Fact]
    public void An_auxiliary_model_with_more_tokens_does_not_replace_the_one_that_answered()
    {
        var usage = ParseLines(
                """{"type":"assistant","message":{"model":"claude-sonnet-5-5","content":[{"type":"text","text":"oi"}]}}""",
                """{"type":"result","is_error":false,"result":"x","duration_ms":10,"modelUsage":{"claude-haiku-4-5":{"inputTokens":90000,"outputTokens":300},"claude-sonnet-5-5":{"inputTokens":10,"outputTokens":6000}}}""")
            .OfType<ClaudeUsage>().Single();

        Assert.Equal("claude-sonnet-5-5", usage.Model);
    }

    [Fact]
    public void Without_per_model_usage_the_last_real_assistant_model_is_used()
    {
        var events = ParseLines(
            """{"type":"system","subtype":"init","model":"sonnet"}""",
            """{"type":"assistant","message":{"model":"claude-sonnet-5-5","content":[{"type":"text","text":"oi"}]}}""",
            """{"type":"result","is_error":false,"result":"oi","duration_ms":1}""");

        Assert.Equal("claude-sonnet-5-5", events.OfType<ClaudeUsage>().Single().Model);
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("0.5", 0.5)]
    [InlineData("1.2e-5", 0.000012)]
    public void Cost_accepts_plain_and_scientific_numbers(string json, double expected)
    {
        var usage = ParseLines($$$"""{"type":"result","is_error":false,"result":"x","total_cost_usd":{{{json}}}}""").OfType<ClaudeUsage>().Single();

        Assert.Equal(expected, (double)usage.CostUsd!.Value, 9);
    }

    [Fact]
    public void Missing_usage_fields_default_to_zero_and_a_missing_cost_stays_null()
    {
        var usage = ParseLines("""{"type":"result","is_error":false,"result":"x"}""").OfType<ClaudeUsage>().Single();

        Assert.Equal(0, usage.InputTokens);
        Assert.Equal(0, usage.OutputTokens);
        Assert.Equal(0, usage.DurationMs);
        Assert.Null(usage.CostUsd);
        Assert.Null(usage.Turns);
        Assert.Null(usage.Model);
    }

    [Fact]
    public void A_result_line_without_a_type_it_knows_still_never_throws()
    {
        var events = ParseLines("""{"type":"assistant"}""", """{"type":"user"}""", """{"foo":1}""", """{"type":"result"}""");

        // Três linhas incompletas viram Raw; o resultado vazio vira Usage (zerado) e Result (sem texto).
        Assert.Equal(3, events.OfType<ClaudeRaw>().Count());
        Assert.Single(events.OfType<ClaudeUsage>());
        Assert.Equal(string.Empty, Assert.Single(events.OfType<ClaudeResult>()).Text);
        Assert.Empty(events.OfType<ClaudeText>());
    }
}
