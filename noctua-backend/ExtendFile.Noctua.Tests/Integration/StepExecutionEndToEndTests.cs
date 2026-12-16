using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>
/// Pipeline real com o CLI falso (fixtures de stream-json), repositório git temporário com remoto local e <c>gh</c> falso.
/// O "trabalho" do Claude falso é um script que cria arquivos e faz commits na pasta onde a etapa roda.
/// </summary>
public class StepExecutionEndToEndTests : IAsyncLifetime
{
    private const string CommitHook = """
        case "$n" in
          2) echo "# Plano" > plano.md ;;
          3|4|5) echo "nova funcionalidade" > feature.txt
             git add -A
             git -c user.name=Falso -c user.email=falso@noctua.local -c commit.gpgsign=false commit -q -m "feat: nova funcionalidade" ;;
        esac
        """;

    /// <summary>Para as execuções de uma etapa só: a chamada número 1 já é a de código.</summary>
    private const string CommitOnFirstCall = """
        echo "nova funcionalidade" > feature.txt
        git add -A
        git -c user.name=Falso -c user.email=falso@noctua.local -c commit.gpgsign=false commit -q -m "feat: nova funcionalidade"
        """;

    private RunEngineKit _kit = null!;
    private string _repo = null!;
    private string _remote = null!;

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        _kit?.Dispose();
        return Task.CompletedTask;
    }

    private async Task StartAsync(
        string[]? fixtures = null, bool ghFails = false, string? hook = CommitOnFirstCall, string? policy = null)
    {
        _kit = await CreatePipelineAsync(new PipelineOptions
        {
            Claude = new FakeClaudeOptions { Fixtures = fixtures ?? ["etapa-pesquisa.jsonl", "etapa-plano.jsonl", "etapa-codigo.jsonl"], Hook = hook },
            GhFails = ghFails
        });
        (_repo, _remote) = GitTestHelper.InitRepositoryWithRemote(_kit.Temp.Combine("kerdos"), _kit.Temp.Combine("remoto.git"));
        Workspace = await CreateRepositoryWorkspaceAsync(policy);
    }

    private Guid Workspace { get; set; }

    private async Task<Guid> CreateRepositoryWorkspaceAsync(string? policy)
    {
        var response = await _kit.Client.PostAsJsonAsync("/api/v1/workspaces", new { name = "Kerdos" + Guid.NewGuid().ToString("N")[..4], path = _repo, localChangesPolicy = policy });
        return (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    private async Task<Guid> RunNowAsync(Guid automationId)
    {
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var result = await _kit.SendAsync(new RunNowCommand(automationId, new RunAutomationRequest(null)));
        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
        return result.Value.Id;
    }

    private static Dictionary<string, object?> WithPush(Dictionary<string, object?> step, bool push)
    {
        step["permissions"] = new
        {
            writeFiles = true, deleteFiles = false, webAccess = false, allowedSites = Array.Empty<string>(),
            allowedCommands = new[] { "git", "gh" }, allowedMcpServers = Array.Empty<string>(), pushCode = push
        };
        return step;
    }

    private async Task<Guid> CreateCodeAutomationAsync(bool push = true, string name = "Novas features")
        => await _kit.CreateAutomationAsync(name, steps: [WithPush(Step("codigo", "Implemente a funcionalidade.", "Code", workspaceId: Workspace), push)]);

    private async Task<RunResponse> RunToEndAsync(Guid runId)
    {
        RunResponse run = null!;
        for (var guard = 0; guard < 10; guard++)
        {
            run = await _kit.AdvanceAsync(runId);
            if (run.State is not (RunState.Queued or RunState.Running))
                break;

            // As passagens são ordenadas pelo horário de início: com o relógio parado todas empatariam.
            _kit.Clock.Advance(TimeSpan.FromSeconds(1));
        }

        return run;
    }

    // ---------- 6.2 Pesquisa → Plano → PR

    [Fact]
    public async Task Research_plan_and_code_run_linearly_ending_in_a_pull_request_on_a_separate_branch()
    {
        if (!FakeClaude.IsSupported) return;
        await StartAsync(hook: CommitHook);
        var id = await _kit.CreateAutomationAsync("Novas features", steps:
        [
            Step("pesquisa", "Pesquise metas.", "WebResearch", to: "plano"),
            Step("plano", "Planeje com base em: {etapas.pesquisa.resumo}", "Planning", to: "codigo"),
            WithPush(Step("codigo", "Implemente conforme o plano:\n{etapas.plano.plano}", "Code", workspaceId: Workspace), push: true)
        ]);
        var mainBefore = GitTestHelper.Run(_repo, "rev-parse", "main");
        var remoteMainBefore = GitTestHelper.Run(_remote, "rev-parse", "main");
        var runId = await RunNowAsync(id);

        var run = await RunToEndAsync(runId);

        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(["pesquisa", "plano", "codigo"], run.Steps.Select(s => s.StepKey));
        Assert.All(run.Steps, s => Assert.Equal(StepRunState.Succeeded, s.State));

        // O Claude de cada etapa recebeu o retorno da anterior.
        Assert.Contains("Planeje com base em: Dois itens relevantes sobre metas.", _kit.Claude!.StandardInputOf(2));
        Assert.Contains("Implemente conforme o plano:\n1. Modelar 2. Implementar 3. Testar", _kit.Claude.StandardInputOf(3));

        // Branch própria com o commit, enviada ao remoto; a base e a cópia do usuário ficam como estavam.
        var code = run.Steps[2].Details!;
        var branch = code.Artifacts!.Branch!;
        Assert.Matches(new Regex(@"^noctua/novas-features/2026-12-\d\d-\d{4}$"), branch);
        Assert.Contains($"refs/heads/{branch}", GitTestHelper.Run(_remote, "for-each-ref", "--format=%(refname)"));
        Assert.Equal(mainBefore, GitTestHelper.Run(_repo, "rev-parse", "main"));
        Assert.Equal(remoteMainBefore, GitTestHelper.Run(_remote, "rev-parse", "main"));
        Assert.Equal("main", GitTestHelper.Run(_repo, "branch", "--show-current"));
        Assert.Empty(GitTestHelper.Run(_repo, "status", "--porcelain"));
        Assert.Equal("1", GitTestHelper.Run(_repo, "rev-list", "--count", $"main..{branch}"));
        Assert.Single(GitTestHelper.Run(_repo, "worktree", "list").Split('\n'));

        // PR aberto pelo Noctua (gh falso), da branch da execução para a base, e o link nos artefatos.
        Assert.Equal(1, _kit.Gh!.CallCount);
        Assert.Equal(["pr", "create"], _kit.Gh.Arguments.Take(2));
        Assert.Equal(branch, _kit.Gh.Argument("--head"));
        Assert.Equal("main", _kit.Gh.Argument("--base"));
        Assert.Equal(FakeGh.PullRequestUrl, code.Artifacts.PullRequestUrl);
        Assert.Equal(["feature.txt"], code.Artifacts.Files);

        // Etapa sem espaço: arquivo copiado para os artefatos; pasta temporária e worktrees sumiram.
        var plan = run.Steps[1].Details!;
        Assert.Equal(["plano.md"], plan.Artifacts!.Files);
        var home = _kit.Factory.Home.Path;
        Assert.True(File.Exists(Path.Combine(home, "artifacts", runId.ToString("N"), "plano.md")));
        Assert.False(Directory.Exists(Path.Combine(home, "tmp", runId.ToString("N"))));
        Assert.Empty(Directory.GetDirectories(Path.Combine(home, "worktrees")));

        // Links e retorno padrão guardados para as etapas seguintes.
        Assert.Equal(["https://exemplo.com/a"], run.Steps[0].Details!.Artifacts!.Links);
        using var fields = JsonDocument.Parse(run.Steps[2].Output!.FieldsJson);
        Assert.Equal("ok", fields.RootElement.GetProperty("status_testes").GetString());
        Assert.Equal(branch, fields.RootElement.GetProperty("artefatos").GetProperty("branch").GetString());

        // Permissões efetivas chegaram ao CLI: push e PR sempre negados; modelo e consumo registrados.
        var args = _kit.Claude.ArgumentsOf(3);
        Assert.Contains("--disallowedTools", args);
        Assert.Contains("Bash(git push:*)", args);
        Assert.Contains("Bash(gh pr:*)", args);
        // O Claude da última etapa rodou na cópia isolada da execução, não na pasta do usuário.
        Assert.Contains("worktrees", _kit.Claude.WorkingDirectory);
        Assert.Contains(runId.ToString("N"), _kit.Claude.WorkingDirectory);
        Assert.All(run.Steps, s =>
        {
            Assert.Equal("claude-sonnet-5-5", s.Details!.EffectiveModel);
            Assert.Equal(1200, s.Details.Usage!.InputTokens);
            Assert.Equal(340, s.Details.Usage.OutputTokens);
            Assert.Null(s.Details.Usage.CostUsd);
        });

        // Log completo da execução, em ordem, das três etapas.
        var log = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs/{runId}/log?pageSize=100"));
        var items = log.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(3, items.Select(i => i.GetProperty("stepRunId").GetGuid()).Distinct().Count());
        Assert.Equal(3, items.Count(i => i.GetProperty("type").GetString() == "step-finished"));
        Assert.Contains(items, i => i.GetProperty("type").GetString() == "tool-use");
    }

    [Fact]
    public async Task Without_the_push_permission_the_commits_stay_on_the_local_branch_and_no_pr_is_opened()
    {
        if (!FakeClaude.IsSupported) return;
        await StartAsync(["etapa-codigo.jsonl"]);
        var id = await CreateCodeAutomationAsync(push: false);

        var run = await RunToEndAsync(await RunNowAsync(id));

        Assert.Equal(RunState.Completed, run.State);
        var artifacts = run.Steps.Single().Details!.Artifacts!;
        Assert.NotNull(artifacts.Branch);
        Assert.Null(artifacts.PullRequestUrl);
        Assert.Equal(0, _kit.Gh!.CallCount);
        Assert.DoesNotContain(artifacts.Branch, GitTestHelper.Run(_remote, "for-each-ref", "--format=%(refname)"));
        Assert.Equal("1", GitTestHelper.Run(_repo, "rev-list", "--count", $"main..{artifacts.Branch}"));
    }

    [Fact]
    public async Task A_step_without_commits_does_not_push_or_open_a_pr()
    {
        if (!FakeClaude.IsSupported) return;
        await StartAsync(["etapa-codigo.jsonl"], hook: null);
        var id = await CreateCodeAutomationAsync();

        var run = await RunToEndAsync(await RunNowAsync(id));

        Assert.Equal(RunState.Completed, run.State);
        Assert.Null(run.Steps.Single().Details!.Artifacts!.PullRequestUrl);
        Assert.Equal(0, _kit.Gh!.CallCount);
    }

    [Fact]
    public async Task When_the_pr_cannot_be_opened_the_step_fails_but_the_pushed_work_is_kept()
    {
        if (!FakeClaude.IsSupported) return;
        await StartAsync(["etapa-codigo.jsonl"], ghFails: true);
        var id = await CreateCodeAutomationAsync();

        var run = await RunToEndAsync(await RunNowAsync(id));

        Assert.Equal(RunState.Failed, run.State);
        var failure = run.Steps.Single().Failure!;
        Assert.Equal(FailureKind.Configuration, failure.Kind);
        Assert.Contains("o PR não abriu", failure.Message);
        Assert.Contains("refs/heads/noctua/", GitTestHelper.Run(_remote, "for-each-ref", "--format=%(refname)"));
    }

    // ---------- 2.2 alterações locais e colisão de branch

    [Fact]
    public async Task Isolated_copy_policy_works_on_a_separate_copy_and_never_touches_the_users_uncommitted_files()
    {
        if (!FakeClaude.IsSupported) return;
        await StartAsync(["etapa-codigo.jsonl"], policy: "IsolatedCopy");
        File.AppendAllText(Path.Combine(_repo, "README.md"), "alteração do usuário\n");
        File.WriteAllText(Path.Combine(_repo, "rascunho.txt"), "ainda não salvo\n");
        var statusBefore = GitTestHelper.Run(_repo, "status", "--porcelain");
        var id = await CreateCodeAutomationAsync(push: false);

        var run = await RunToEndAsync(await RunNowAsync(id));

        Assert.Equal(RunState.Completed, run.State);
        Assert.Equal(statusBefore, GitTestHelper.Run(_repo, "status", "--porcelain"));
        Assert.Equal("main", GitTestHelper.Run(_repo, "branch", "--show-current"));
        Assert.Equal("kerdos\nalteração do usuário\n", File.ReadAllText(Path.Combine(_repo, "README.md")).Replace("\r\n", "\n"));
        Assert.Equal("ainda não salvo\n", File.ReadAllText(Path.Combine(_repo, "rascunho.txt")));
        // O que o Claude viu era a branch base limpa, não as alterações do usuário.
        var branch = run.Steps.Single().Details!.Artifacts!.Branch!;
        Assert.DoesNotContain("rascunho.txt", GitTestHelper.Run(_repo, "ls-tree", "-r", "--name-only", branch));
    }

    [Fact]
    public async Task Fail_policy_stops_the_step_with_a_configuration_error_before_calling_the_claude()
    {
        if (!FakeClaude.IsSupported) return;
        await StartAsync(["etapa-codigo.jsonl"], policy: "Fail");
        File.WriteAllText(Path.Combine(_repo, "rascunho.txt"), "ainda não salvo\n");
        var id = await CreateCodeAutomationAsync();

        var run = await RunToEndAsync(await RunNowAsync(id));

        Assert.Equal(RunState.Failed, run.State);
        var failure = run.Steps.Single().Failure!;
        Assert.Equal(FailureKind.Configuration, failure.Kind);
        Assert.Contains("alterações não salvas", failure.Message);
        Assert.Equal(0, _kit.Claude!.CallCount);
        Assert.Equal("ainda não salvo\n", File.ReadAllText(Path.Combine(_repo, "rascunho.txt")));
        Assert.DoesNotContain("noctua/", GitTestHelper.Run(_repo, "branch", "--list"));
    }

    [Fact]
    public async Task A_branch_name_already_taken_gets_a_numeric_suffix()
    {
        if (!FakeClaude.IsSupported) return;
        await StartAsync(["etapa-codigo.jsonl"]);
        var id = await CreateCodeAutomationAsync(push: false);

        // O relógio não anda entre as duas execuções (a segunda só começa quando a primeira termina): o nome-base coincide.
        var firstRun = await _kit.SendAsync(new RunNowCommand(id, new RunAutomationRequest(null)));
        var first = (await RunToEndAsync(firstRun.Value.Id)).Steps.Single().Details!.Artifacts!.Branch!;
        var secondRun = await _kit.SendAsync(new RunNowCommand(id, new RunAutomationRequest(null)));
        var second = (await RunToEndAsync(secondRun.Value.Id)).Steps.Single().Details!.Artifacts!.Branch!;

        Assert.NotEqual(first, second);
        Assert.Equal(first + "-2", second);
    }

    // ---------- 2.1 / 3.1 / 5.1 detalhes de arquivos

    [Fact]
    public async Task Context_files_inside_the_workspace_are_attached_and_the_total_is_limited_to_100_kb()
    {
        if (!FakeClaude.IsSupported) return;
        await StartAsync(["etapa-codigo.jsonl"]);
        Run("docs");
        File.WriteAllText(Path.Combine(_repo, "docs", "arquitetura.md"), "Camadas: Domain, Application.");
        GitTestHelper.Run(_repo, "add", "-A");
        GitTestHelper.Run(_repo, "commit", "-m", "docs");
        var step = WithPush(Step("codigo", "Leia o contexto.", "Code", workspaceId: Workspace), push: false);
        step["contextFiles"] = new[] { "docs/arquitetura.md" };
        var id = await _kit.CreateAutomationAsync(steps: [step]);

        var run = await RunToEndAsync(await RunNowAsync(id));

        Assert.Equal(RunState.Completed, run.State);
        var sent = _kit.Claude!.StandardInputOf(1);
        Assert.Contains("## docs/arquitetura.md", sent);
        Assert.Contains("Camadas: Domain, Application.", sent);

        File.WriteAllText(Path.Combine(_repo, "docs", "enorme.md"), new string('x', 101 * 1024));
        GitTestHelper.Run(_repo, "add", "-A");
        GitTestHelper.Run(_repo, "commit", "-m", "enorme");
        var big = WithPush(Step("codigo", "Leia.", "Code", workspaceId: Workspace), push: false);
        big["contextFiles"] = new[] { "docs/enorme.md" };
        var bigRun = await RunToEndAsync(await RunNowAsync(await _kit.CreateAutomationAsync(steps: [big])));

        Assert.Equal(RunState.Failed, bigRun.State);
        Assert.Contains("100 KB", bigRun.Steps.Single().Failure!.Message);
        Assert.Equal(1, _kit.Claude.CallCount);

        void Run(string folder) => Directory.CreateDirectory(Path.Combine(_repo, folder));
    }

    [Fact]
    public async Task A_fixture_with_a_denied_tool_lists_the_blocked_actions_and_still_succeeds()
    {
        if (!FakeClaude.IsSupported) return;
        await StartAsync(["ferramenta-negada.jsonl"], hook: null);
        var id = await _kit.CreateAutomationAsync(steps: [Step("livre")]);

        var run = await RunToEndAsync(await RunNowAsync(id));

        Assert.Equal(RunState.Completed, run.State);
        Assert.NotEmpty(run.Steps.Single().Details!.BlockedActions!);
        Assert.Equal("Parcial: duas ações foram bloqueadas.", run.Steps.Single().Output!.Summary);
    }

    [Fact]
    public async Task A_network_fixture_leaves_the_run_waiting_for_the_first_backoff()
    {
        if (!FakeClaude.IsSupported) return;
        await StartAsync(["rede.jsonl"], hook: null);
        var network = await RunNowAsync(await _kit.CreateAutomationAsync(steps: [Step("livre")]));

        var waiting = await _kit.AdvanceAsync(network);

        Assert.Equal(RunState.Waiting, waiting.State);
        Assert.Equal(_kit.Clock.UtcNow.AddMinutes(1), waiting.ResumeAtUtc);
    }
}
