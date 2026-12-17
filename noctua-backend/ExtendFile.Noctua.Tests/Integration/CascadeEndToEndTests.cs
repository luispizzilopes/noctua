using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>
/// "Novas features do Kerdos": Pesquisa → (relevância ≥ 7) Plano → aprovação → uma Implementação por feature, cada uma com
/// o próprio PR → Resumo. Pipeline real, CLI falso, repositório git temporário com remoto local e <c>gh</c> falso.
/// </summary>
public class CascadeEndToEndTests : IAsyncLifetime
{
    private const string Hook = """
        case "$n" in
          2) echo "# Plano" > plano.md ;;
          3|4|5) echo "nova funcionalidade $n" > feature.txt
             git add -A
             git -c user.name=Falso -c user.email=falso@noctua.local -c commit.gpgsign=false commit -q -m "feat: funcionalidade $n" ;;
        esac
        """;

    private static readonly string[] Features = ["Exportar CSV", "Modo escuro", "Busca global"];

    private RunEngineKit _kit = null!;
    private string _repo = null!;
    private string _remote = null!;
    private Guid _workspace;

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        _kit?.Dispose();
        return Task.CompletedTask;
    }

    private async Task StartAsync(string pesquisaFixture = "etapa-pesquisa-kerdos.jsonl")
    {
        _kit = await CreatePipelineAsync(new PipelineOptions
        {
            Claude = new FakeClaudeOptions
            {
                Fixtures = [pesquisaFixture, "etapa-plano.jsonl", "etapa-codigo.jsonl", "etapa-codigo.jsonl", "etapa-codigo.jsonl", "etapa-resumo.jsonl"],
                Hook = Hook
            }
        });
        (_repo, _remote) = GitTestHelper.InitRepositoryWithRemote(_kit.Temp.Combine("kerdos"), _kit.Temp.Combine("remoto.git"));
        var response = await _kit.Client.PostAsJsonAsync("/api/v1/workspaces", new { name = "Kerdos", path = _repo });
        _workspace = (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    private static Dictionary<string, object?> With(Dictionary<string, object?> step, string key, object? value)
    {
        step[key] = value;
        return step;
    }

    private async Task<Guid> CreateAutomationAsync()
    {
        var research = With(With(Step("pesquisa", "Pesquise features que o Kerdos ainda não tem.", "WebResearch"), "returnFields",
            new object[] { new { name = "relevancia", type = "Number", min = 0, max = 10 }, new { name = "features", type = "TextList" } }),
            "links", new object[]
            {
                new { to = "plano", condition = new { kind = "Field", field = "relevancia", @operator = "GreaterThanOrEqual", value = "7" } },
                new { to = "fim", condition = new { kind = "Otherwise" } }
            });

        var plan = With(Step("plano", "Planeje as features: {etapas.pesquisa.conteudo}", "Planning"),
            "links", new object[] { new { to = "implementar", requiresApproval = true } });

        var implement = Step("implementar", "Implemente a feature: {item}", "Code", workspaceId: _workspace);
        implement["permissions"] = new
        {
            writeFiles = true, deleteFiles = false, webAccess = false, allowedSites = Array.Empty<string>(),
            allowedCommands = new[] { "git", "gh" }, allowedMcpServers = Array.Empty<string>(), pushCode = true
        };
        implement["repeat"] = new { sourceStepKey = "pesquisa", field = "features" };
        implement["links"] = new object[] { new { to = "resumo" } };

        var summary = Step("resumo", "Resuma o que foi feito: {etapas.implementar.itens}");

        return await _kit.CreateAutomationAsync("Novas features do Kerdos", steps: [research, plan, implement, summary, Step("fim")]);
    }

    private async Task<RunResponse> AdvanceUntilParkedAsync(Guid runId)
    {
        RunResponse run = null!;
        for (var guard = 0; guard < 30; guard++)
        {
            run = await _kit.AdvanceAsync(runId);
            if (run.State is not (RunState.Queued or RunState.Running))
                return run;

            _kit.Clock.Advance(TimeSpan.FromSeconds(1));   // as passagens são ordenadas pelo horário de início
        }

        return run;
    }

    [Fact]
    public async Task Research_condition_plan_approval_and_one_pull_request_per_feature()
    {
        if (!FakeClaude.IsSupported) return;
        await StartAsync();
        var id = await CreateAutomationAsync();
        var mainBefore = GitTestHelper.Run(_repo, "rev-parse", "main");
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var runId = (await _kit.SendAsync(new RunNowCommand(id, new RunAutomationRequest(null)))).Value.Id;

        // Pesquisa (relevância 8 ≥ 7) → Plano → para pedindo aprovação, sem implementar nada ainda.
        var parked = await AdvanceUntilParkedAsync(runId);

        Assert.Equal(RunState.AwaitingApproval, parked.State);
        Assert.Equal(["pesquisa", "plano"], parked.Steps.Select(s => s.StepKey));
        Assert.Equal((0, true), (parked.Evaluations[0].LinkIndex, parked.Evaluations[0].Result));
        Assert.Equal("implementar", parked.Approvals.Single().NextStepKey);
        Assert.Equal(0, _kit.Gh!.CallCount);
        Assert.Empty(GitTestHelper.Run(_remote, "for-each-ref", "--format=%(refname)", "refs/heads/noctua"));

        // O usuário aprova; cada feature passa por Implementar, com a própria branch e o próprio PR, uma de cada vez.
        await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/runs/{runId}/approval/approve", new { }));
        _kit.Clock.Advance(TimeSpan.FromMinutes(5));   // o usuário leva um tempo para aprovar
        var finished = await AdvanceUntilParkedAsync(runId);

        Assert.Equal(RunState.Completed, finished.State);
        Assert.Equal(["pesquisa", "plano", "implementar", "implementar", "implementar", "resumo"], finished.Steps.Select(s => s.StepKey));
        Assert.Equal(Features.Length, finished.Items.Count(i => i.State == ItemRunState.Succeeded));
        Assert.Equal(Features, finished.Items.Select(i => i.Value));

        var implementations = finished.Steps.Where(s => s.StepKey == "implementar").ToList();
        Assert.Equal([0, 1, 2], implementations.Select(s => s.ItemIndex));
        var branches = implementations.Select(s => s.Details!.Artifacts!.Branch!).ToList();
        Assert.Equal(3, branches.Distinct().Count());
        Assert.Matches(@"^noctua/novas-features-do-kerdos/2026-12-\d\d-\d{4}-exportar-csv$", branches[0]);
        Assert.EndsWith("-modo-escuro", branches[1]);
        Assert.EndsWith("-busca-global", branches[2]);
        Assert.All(implementations, s => Assert.Equal(FakeGh.PullRequestUrl, s.Details!.Artifacts!.PullRequestUrl));

        // Os PRs saíram de cada branch para a base, e a base e a cópia do usuário seguem como estavam.
        Assert.Equal(3, _kit.Gh.CallCount);
        var remoteBranches = GitTestHelper.Run(_remote, "for-each-ref", "--format=%(refname:short)", "refs/heads/noctua");
        Assert.All(branches, b => Assert.Contains(b, remoteBranches));
        Assert.Equal(mainBefore, GitTestHelper.Run(_repo, "rev-parse", "main"));
        Assert.Equal(mainBefore, GitTestHelper.Run(_remote, "rev-parse", "main"));
        Assert.Equal("main", GitTestHelper.Run(_repo, "branch", "--show-current"));
        Assert.Empty(GitTestHelper.Run(_repo, "status", "--porcelain"));
        Assert.Empty(Directory.GetDirectories(Path.Combine(_kit.Factory.Home.Path, "worktrees")));

        // O Resumo recebeu a lista com o resultado de cada feature.
        var summaryInput = _kit.Claude!.StandardInputOf(6);
        Assert.Contains("Resuma o que foi feito:", summaryInput);
        Assert.Contains("Exportar CSV", summaryInput);
        Assert.Contains("Busca global", summaryInput);
        Assert.Contains("\"estado\":\"sucesso\"", summaryInput);

        // Cada implementação enxergou o item certo e o log guarda o caminho todo.
        Assert.Contains("Implemente a feature: Exportar CSV", _kit.Claude.StandardInputOf(3));
        Assert.Contains("Implemente a feature: Modo escuro", _kit.Claude.StandardInputOf(4));
        Assert.Contains("Implemente a feature: Busca global", _kit.Claude.StandardInputOf(5));
        var log = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/runs/{runId}/log?pageSize=100"));
        Assert.Equal(6, log.GetProperty("items").EnumerateArray().Count(i => i.GetProperty("type").GetString() == "step-finished"));
        Assert.All(finished.Steps, s => Assert.Equal(1200, s.Details!.Usage!.InputTokens));
    }

    [Fact]
    public async Task The_user_can_edit_the_plan_when_approving_and_the_implementation_receives_the_edited_version()
    {
        if (!FakeClaude.IsSupported) return;
        await StartAsync();
        var id = await CreateAutomationAsync();
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var runId = (await _kit.SendAsync(new RunNowCommand(id, new RunAutomationRequest(null)))).Value.Id;
        await AdvanceUntilParkedAsync(runId);

        await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/runs/{runId}/approval/approve",
            new { editedOutput = new { summary = "Plano ajustado pelo usuário." } }));
        _kit.Clock.Advance(TimeSpan.FromMinutes(5));
        var finished = await AdvanceUntilParkedAsync(runId);

        Assert.Equal(RunState.Completed, finished.State);
        Assert.Equal(2, finished.OutputVersions.Count);
        Assert.Contains(finished.OutputVersions, v => v.Edited && v.Output.Summary == "Plano ajustado pelo usuário.");
    }

    [Fact]
    public async Task Rejecting_the_plan_ends_the_run_without_implementing_anything()
    {
        if (!FakeClaude.IsSupported) return;
        await StartAsync();
        var id = await CreateAutomationAsync();
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var runId = (await _kit.SendAsync(new RunNowCommand(id, new RunAutomationRequest(null)))).Value.Id;
        await AdvanceUntilParkedAsync(runId);

        await ReadAsync(await _kit.Client.PostAsJsonAsync($"/api/v1/runs/{runId}/approval/reject", new { mode = "End", comment = "fora do escopo" }));

        var run = await _kit.GetRunAsync(runId);
        Assert.Equal(RunState.Rejected, run.State);
        Assert.Equal(0, _kit.Gh!.CallCount);
        Assert.Equal(2, _kit.Claude!.CallCount);
    }
}
