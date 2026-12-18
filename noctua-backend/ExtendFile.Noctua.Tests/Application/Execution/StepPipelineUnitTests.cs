using System.Text.Json;
using ExtendFile.Noctua.Application.Interfaces.Realtime;
using ExtendFile.Noctua.Application.Modules.Execution.Pipeline;
using ExtendFile.Noctua.Domain.Interfaces.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Claude.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Application.Execution;

public class StepPipelineUnitTests
{
    // ---------- 1.1 ordem dos passos e parada no primeiro erro

    private sealed class Recorder : IStepPipelineStep
    {
        private readonly string _name;
        private readonly List<string> _calls;
        private readonly StepOutcome? _outcome;

        private readonly bool _setsResult;

        public Recorder(string name, List<string> calls, StepOutcome? outcome = null, bool setsResult = false)
        {
            _name = name;
            _calls = calls;
            _outcome = outcome;
            _setsResult = setsResult;
        }

        public Task<StepOutcome?> ExecuteAsync(StepExecutionContext context, CancellationToken cancellationToken)
        {
            _calls.Add(_name);
            if (_setsResult)
                context.Result = new ParsedResult("sucesso", "pronto", "conteúdo", [], [], new System.Text.Json.Nodes.JsonObject());
            context.OnCleanup(() =>
            {
                _calls.Add("cleanup " + _name);
                return Task.CompletedTask;
            });
            return Task.FromResult(_outcome);
        }
    }

    private sealed class PassthroughMasker : ISecretMasker
    {
        public string Mask(string? text) => text?.Replace("segredo-xyz", ISecretMasker.Replacement) ?? string.Empty;
    }

    private sealed class MaskerFactory : ISecretMaskerFactory
    {
        public Task<ISecretMasker> CreateAsync(CancellationToken cancellationToken = default) => Task.FromResult<ISecretMasker>(new PassthroughMasker());
    }

    private sealed class MemoryLog : IRunLogStore
    {
        public List<RunLogEntry> Entries { get; } = [];

        public Task AppendAsync(Guid runId, IReadOnlyList<RunLogEntry> entries, CancellationToken cancellationToken = default)
        {
            lock (Entries)
                Entries.AddRange(entries);
            return Task.CompletedTask;
        }

        public Task DeleteAsync(Guid runId, CancellationToken cancellationToken = default)
        {
            lock (Entries)
                Entries.Clear();
            return Task.CompletedTask;
        }

        public Task<RunLogPage> ReadAsync(Guid runId, int skip, int take, CancellationToken cancellationToken = default)
            => Task.FromResult(new RunLogPage(Entries.Skip(skip).Take(take).ToList(), Entries.Count));
    }

    private sealed class NullRealtime : IRealtimeNotifier
    {
        public bool HasConnectedClients => false;
        public Task PublishAsync(string eventName, object payload, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task DisconnectAllAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }

    private static StepExecutionRequest Request()
    {
        var step = new StepDocument("pesquisa", "Pesquisa", "Faça.", ActionType.Free);
        return new StepExecutionRequest(
            Guid.NewGuid(), Guid.NewGuid(), "Auto", new AutomationDocument("Auto", Steps: [step]), step, null, 1,
            new Dictionary<string, string>(), new Dictionary<string, StepOutput>(), false, StepRunId: Guid.NewGuid());
    }

    private static StepExecutionPipeline Pipeline(params IStepPipelineStep[] steps)
        => new(steps, new MaskerFactory(), new MemoryLog(), new NullRealtime(), new FakeClock(), new FixedTimeZoneProvider());

    private static StepOutcome Done(string summary) => StepOutcome.Succeeded(new StepOutput(summary));

    [Fact]
    public async Task Steps_run_in_order_and_cleanups_run_in_reverse_order()
    {
        var calls = new List<string>();
        var pipeline = Pipeline(new Recorder("a", calls), new Recorder("b", calls), new Recorder("c", calls, setsResult: true));

        var outcome = await pipeline.ExecuteAsync(Request(), CancellationToken.None);

        Assert.Equal(StepOutcomeKind.Succeeded, outcome.Kind);
        Assert.Equal("pronto", outcome.Output!.Summary);
        Assert.Equal(["a", "b", "c", "cleanup c", "cleanup b", "cleanup a"], calls);
    }

    [Fact]
    public async Task The_first_step_that_returns_a_result_ends_the_chain_but_cleanups_still_run()
    {
        var calls = new List<string>();
        var failure = StepOutcome.Failed(new StepFailure(FailureKind.Configuration, "errado"));
        var pipeline = Pipeline(new Recorder("a", calls), new Recorder("b", calls, failure), new Recorder("c", calls));

        var outcome = await pipeline.ExecuteAsync(Request(), CancellationToken.None);

        Assert.Equal(StepOutcomeKind.Failed, outcome.Kind);
        Assert.Equal(["a", "b", "cleanup b", "cleanup a"], calls);
    }

    [Fact]
    public async Task Cancellation_becomes_a_cancelled_outcome_and_cleans_up()
    {
        var calls = new List<string>();
        using var cts = new CancellationTokenSource();
        var cancelling = new CancellingStep(cts, calls);
        var pipeline = Pipeline(cancelling, new Recorder("b", calls));

        var outcome = await pipeline.ExecuteAsync(Request(), cts.Token);

        Assert.Equal(StepOutcomeKind.Cancelled, outcome.Kind);
        Assert.Equal(["cancel", "cleanup cancel"], calls);
    }

    private sealed class CancellingStep : IStepPipelineStep
    {
        private readonly CancellationTokenSource _source;
        private readonly List<string> _calls;

        public CancellingStep(CancellationTokenSource source, List<string> calls)
        {
            _source = source;
            _calls = calls;
        }

        public async Task<StepOutcome?> ExecuteAsync(StepExecutionContext context, CancellationToken cancellationToken)
        {
            _calls.Add("cancel");
            context.OnCleanup(() =>
            {
                _calls.Add("cleanup cancel");
                return Task.CompletedTask;
            });
            await _source.CancelAsync();
            cancellationToken.ThrowIfCancellationRequested();
            return null;
        }
    }

    // ---------- 3.1 renderizador

    private static RenderContext Render(
        string[]? defined = null, Dictionary<string, string>? values = null, string? item = null,
        Dictionary<string, StepOutput>? previous = null, Dictionary<string, string>? secrets = null)
        => new(defined ?? [], values ?? [], item, previous ?? [], new DateTime(2026, 12, 16, 14, 30, 0), secrets ?? []);

    [Fact]
    public void Renders_variables_item_previous_steps_date_time_and_secrets_in_one_pass()
    {
        var previous = new Dictionary<string, StepOutput>
        {
            ["pesquisa"] = new("Resumo da pesquisa", """{"itens":["A","B"],"conteudo":"texto longo","relevancia":7}""")
        };
        var result = InstructionRenderer.Render(
            "{tema} / {item} / {etapas.pesquisa.resumo} / {etapas.pesquisa.itens} / {etapas.pesquisa.conteudo} / {etapas.pesquisa.relevancia} / {execucao.data} {execucao.hora} / {segredos.TOKEN}",
            Render(["tema"], new() { ["tema"] = "metas" }, "item 1", previous, new() { ["TOKEN"] = "s3gredo" }));

        Assert.False(result.IsError);
        Assert.Equal("metas / item 1 / Resumo da pesquisa / [\"A\",\"B\"] / texto longo / 7 / 2026-12-16 14:30 / s3gredo", result.Value);
    }

    [Fact]
    public void A_substituted_value_is_never_read_again_as_a_placeholder()
    {
        var result = InstructionRenderer.Render("{tema}", Render(["tema"], new() { ["tema"] = "{segredos.TOKEN}" }, secrets: new() { ["TOKEN"] = "x" }));

        Assert.Equal("{segredos.TOKEN}", result.Value);
    }

    [Theory]
    [InlineData("{inexistente}", "variável \"inexistente\"")]
    [InlineData("{item}", "{item}")]
    [InlineData("{etapas.fantasma.resumo}", "etapa \"fantasma\"")]
    [InlineData("{etapas.pesquisa.nada}", "campo \"nada\"")]
    [InlineData("{segredos.AUSENTE}", "segredo \"AUSENTE\"")]
    public void A_reference_to_something_that_does_not_exist_is_a_configuration_error(string text, string expected)
    {
        var previous = new Dictionary<string, StepOutput> { ["pesquisa"] = new("r", "{}") };

        var result = InstructionRenderer.Render(text, Render(previous: previous));

        Assert.True(result.IsError);
        Assert.Contains(expected, result.FirstError.Description);
    }

    [Fact]
    public void Origin_placeholders_read_the_result_of_the_chained_origin_run()
    {
        var variables = new Dictionary<string, string>
        {
            ["origem.resumo"] = "Achei 2 features.", ["origem.estado"] = "Completed", ["origem.campos.encontrou"] = "true"
        };

        var result = InstructionRenderer.Render(
            "{origem.resumo} / {origem.estado} / {origem.campos.encontrou}", Render(values: variables));

        Assert.Equal("Achei 2 features. / Completed / true", result.Value);
    }

    [Fact]
    public void An_origin_placeholder_in_a_run_that_was_not_chained_is_a_configuration_error()
    {
        var result = InstructionRenderer.Render("{origem.resumo}", Render());

        Assert.True(result.IsError);
        Assert.Contains("gatilho encadeado", result.FirstError.Description);
    }

    [Fact]
    public void An_origin_field_the_origin_did_not_return_is_a_configuration_error_naming_it()
    {
        var result = InstructionRenderer.Render("{origem.campos.nada}", Render(values: new Dictionary<string, string> { ["origem.estado"] = "Completed" }));

        Assert.True(result.IsError);
        Assert.Contains("\"nada\"", result.FirstError.Description);
    }

    [Fact]
    public void Task_placeholders_read_the_task_the_run_was_triggered_from()
    {
        var variables = new Dictionary<string, string>
        {
            ["tarefa.titulo"] = "Exportar relatório em PDF", ["tarefa.resumo"] = "Pedido por três usuários.",
            ["tarefa.conteudo"] = "Exportar relatório em PDF\nPedido por três usuários.", ["tarefa.links"] = "https://github.com/acme/kerdos/pull/42"
        };

        var result = InstructionRenderer.Render("{tarefa.titulo} | {tarefa.resumo} | {tarefa.links}", Render(values: variables));

        Assert.Equal("Exportar relatório em PDF | Pedido por três usuários. | https://github.com/acme/kerdos/pull/42", result.Value);
    }

    [Fact]
    public void A_task_placeholder_in_a_run_that_did_not_come_from_a_task_is_a_configuration_error()
    {
        var result = InstructionRenderer.Render("{tarefa.titulo}", Render());

        Assert.True(result.IsError);
        Assert.Contains("a partir de uma tarefa", result.FirstError.Description);
    }

    [Fact]
    public void Braces_that_are_not_placeholders_stay_as_text()
    {
        var text = "Responda {\"a\": 1} e [colchetes] e {Maiúscula}";

        Assert.Equal(text, InstructionRenderer.Render(text, Render()).Value);
    }

    [Fact]
    public void Context_files_are_appended_after_the_instruction()
    {
        var text = ContextAttachment.Append("Leia.", [("docs/a.md", "conteúdo A")]);

        Assert.StartsWith("Leia.", text);
        Assert.Contains("## docs/a.md", text);
        Assert.Contains("conteúdo A", text);
    }

    // ---------- 3.2 mapa de permissões

    private static PermissionSet Perms(
        bool write = false, bool delete = false, bool web = false, string[]? sites = null, string[]? commands = null,
        string[]? mcp = null, bool push = false)
        => new(write, delete, web, sites ?? [], commands ?? [], mcp ?? [], push);

    [Fact]
    public void Read_only_allows_the_four_read_tools_and_denies_everything_else_by_name()
    {
        var tools = PermissionToolMapper.Map(PermissionSet.Blocked);

        Assert.Equal(["Read", "Glob", "Grep", "LS"], tools.Allowed);
        Assert.Equal(ClaudePermissionMode.Default, tools.PermissionMode);
        foreach (var denied in new[] { "Write", "Edit", "MultiEdit", "NotebookEdit", "Bash(rm:*)", "WebSearch", "WebFetch", "Bash" })
            Assert.Contains(denied, tools.Denied);
    }

    [Fact]
    public void Writing_allows_the_edit_tools_and_accepts_edits()
    {
        var tools = PermissionToolMapper.Map(Perms(write: true));

        Assert.All(new[] { "Write", "Edit", "MultiEdit", "NotebookEdit" }, tool => Assert.Contains(tool, tools.Allowed));
        Assert.DoesNotContain("Write", tools.Denied);
        Assert.Equal(ClaudePermissionMode.AcceptEdits, tools.PermissionMode);
    }

    [Fact]
    public void Deleting_is_only_allowed_when_granted()
    {
        Assert.Contains("Bash(rm:*)", PermissionToolMapper.Map(Perms(delete: true)).Allowed);
        Assert.Contains("Bash(rm:*)", PermissionToolMapper.Map(Perms()).Denied);
    }

    [Fact]
    public void Web_without_a_site_list_allows_search_and_fetch()
    {
        var tools = PermissionToolMapper.Map(Perms(web: true));

        Assert.Contains("WebSearch", tools.Allowed);
        Assert.Contains("WebFetch", tools.Allowed);
    }

    [Fact]
    public void Web_with_a_site_list_allows_only_fetching_those_domains()
    {
        var tools = PermissionToolMapper.Map(Perms(web: true, sites: ["exemplo.com", "docs.dev"]));

        Assert.Contains("WebFetch(domain:exemplo.com)", tools.Allowed);
        Assert.Contains("WebFetch(domain:docs.dev)", tools.Allowed);
        Assert.DoesNotContain("WebFetch", tools.Allowed);
        Assert.DoesNotContain("WebSearch", tools.Allowed);
        Assert.Contains("WebSearch", tools.Denied);
    }

    [Fact]
    public void Commands_become_bash_rules_one_by_one_and_without_commands_bash_is_denied()
    {
        var tools = PermissionToolMapper.Map(Perms(commands: ["dotnet test", "git"]));

        Assert.Contains("Bash(dotnet test:*)", tools.Allowed);
        Assert.Contains("Bash(git:*)", tools.Allowed);
        Assert.DoesNotContain("Bash", tools.Denied);
        Assert.Contains("Bash", PermissionToolMapper.Map(Perms()).Denied);
    }

    [Fact]
    public void Mcp_servers_are_passed_through()
        => Assert.Equal(["sheets"], PermissionToolMapper.Map(Perms(mcp: ["sheets"])).McpServers);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Push_and_pull_request_commands_are_always_denied_even_with_git_and_gh_allowed(bool pushPermission)
    {
        var tools = PermissionToolMapper.Map(Perms(commands: ["git", "gh"], push: pushPermission));

        Assert.Contains("Bash(git push:*)", tools.Denied);
        Assert.Contains("Bash(gh pr:*)", tools.Denied);
        Assert.DoesNotContain("Bash(git push:*)", tools.Allowed);
        Assert.DoesNotContain("Bash(gh pr:*)", tools.Allowed);
    }

    // ---------- 4.3 contrato de retorno

    private static string Block(string json) => $"Pronto.\n```noctua-result\n{json}\n```";

    private static readonly ReturnField Relevance = new("relevancia", ReturnFieldType.Number, 0, 10);

    [Fact]
    public void Reads_the_last_block_with_status_summary_content_fields_and_artifacts()
    {
        var text = Block("""{"status":"nada_encontrado","resumo":"vazio","conteudo":"nada","campos":{"relevancia":3},"artefatos":{"arquivos":["a.md"],"links":["https://x.dev"]}}""");

        var (result, problems) = StepResultContract.Parse(text, [Relevance], requireFields: true);

        Assert.Empty(problems);
        Assert.True(result!.NothingFound);
        Assert.Equal("vazio", result.Summary);
        Assert.Equal(["a.md"], result.Files);
        Assert.Equal(["https://x.dev"], result.Links);
        Assert.Equal(3, result.Fields["relevancia"]!.GetValue<int>());
    }

    [Fact]
    public void The_last_block_wins_when_there_are_several()
    {
        var text = Block("""{"resumo":"primeiro"}""") + "\n" + Block("""{"resumo":"segundo"}""");

        Assert.Equal("segundo", StepResultContract.Parse(text, [], false).Result!.Summary);
    }

    [Theory]
    [InlineData("""{"campos":{"relevancia":15}}""", "fora da faixa")]
    [InlineData("""{"campos":{"relevancia":-1}}""", "fora da faixa")]
    [InlineData("""{"campos":{"relevancia":"alta"}}""", "deve ser um número")]
    [InlineData("""{"campos":{}}""", "Falta o campo \"relevancia\"")]
    [InlineData("""{"status":"talvez","campos":{"relevancia":1}}""", "status")]
    public void Invalid_fields_are_reported_in_portuguese(string json, string expected)
    {
        var (result, problems) = StepResultContract.Parse(Block(json), [Relevance], requireFields: true);

        Assert.Null(result);
        Assert.Contains(problems, p => p.Contains(expected));
    }

    [Fact]
    public void Checks_boolean_text_list_and_object_list_types()
    {
        ReturnField[] fields =
        [
            new("ok", ReturnFieldType.Boolean), new("itens", ReturnFieldType.TextList), new("dados", ReturnFieldType.ObjectList),
            new("nome", ReturnFieldType.Text)
        ];

        var valid = StepResultContract.Parse(Block("""{"campos":{"ok":true,"itens":["a"],"dados":[{"x":1}],"nome":"n"}}"""), fields, true);
        var invalid = StepResultContract.Parse(Block("""{"campos":{"ok":"sim","itens":[1],"dados":["x"],"nome":3}}"""), fields, true);

        Assert.NotNull(valid.Result);
        Assert.Equal(4, invalid.Problems.Count);
    }

    [Fact]
    public void Without_a_block_the_text_is_the_content_unless_fields_are_required()
    {
        var optional = StepResultContract.Parse("Só texto.", [Relevance], requireFields: false);
        var required = StepResultContract.Parse("Só texto.", [Relevance], requireFields: true);

        Assert.Equal("Só texto.", optional.Result!.Content);
        Assert.Equal(StepResultContract.StatusSucceeded, optional.Result.Status);
        Assert.Null(required.Result);
        Assert.Contains("noctua-result", required.Problems.Single());
    }

    [Fact]
    public void A_broken_json_block_is_a_problem_not_an_exception()
    {
        var (result, problems) = StepResultContract.Parse(Block("{ não é json"), [], false);

        Assert.Null(result);
        Assert.Contains("JSON", problems.Single());
    }

    [Fact]
    public void Summary_longer_than_280_characters_is_cut_with_an_ellipsis_and_the_content_stays_whole()
    {
        var long500 = new string('a', 500);

        var (result, _) = StepResultContract.Parse(Block(JsonSerializer.Serialize(new { resumo = long500, conteudo = long500 })), [], false);

        Assert.Equal(280, result!.Summary.Length);
        Assert.EndsWith("…", result.Summary);
        Assert.Equal(500, result.Content.Length);
    }

    [Fact]
    public void The_system_prompt_asks_for_the_block_and_lists_the_fields()
    {
        var prompt = StepResultContract.BuildSystemPrompt([Relevance, new("itens", ReturnFieldType.TextList, Description: "o que achou")]);

        Assert.Contains("```noctua-result", prompt);
        Assert.Contains("relevancia (número de 0 a 10)", prompt);
        Assert.Contains("itens (lista de textos): o que achou", prompt);
    }

    [Fact]
    public void The_system_prompt_explains_the_at_mention_only_when_there_are_fields()
    {
        Assert.Contains("\"@nome\" aponta para o campo \"nome\"", StepResultContract.BuildSystemPrompt([Relevance]));
        Assert.DoesNotContain("@nome", StepResultContract.BuildSystemPrompt([]));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(5, 16)]
    [InlineData(6, 30)]
    [InlineData(50, 30)]
    public void Backoff_doubles_from_one_minute_up_to_thirty(int failedAttempts, int minutes)
        => Assert.Equal(TimeSpan.FromMinutes(minutes), RunBackoff.After(failedAttempts));
}
