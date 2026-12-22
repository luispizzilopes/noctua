using System.Net.Http.Json;
using System.Text.RegularExpressions;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.ResumeRun;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>
/// Retomar uma execução de verdade: pipeline real com o CLI falso, repositório git temporário com remoto local e <c>gh</c> falso.
/// Pesquisa → Plano → Código; retoma do Plano com a instrução ajustada (RN-E12 a RN-E14).
/// </summary>
public class ResumeEndToEndTests : IAsyncLifetime
{
    /// <summary>Chamadas 1 a 3 = a execução original (pesquisa, plano, código); 4 e 5 = a retomada (plano, código).</summary>
    private const string Hook = """
        case "$n" in
          2|4) echo "# Plano $n" > plano.md ;;
          3|5) echo "nova funcionalidade $n" > feature.txt
             git add -A
             git -c user.name=Falso -c user.email=falso@noctua.local -c commit.gpgsign=false commit -q -m "feat: nova funcionalidade" ;;
        esac
        """;

    private RunEngineKit _kit = null!;
    private string _repo = null!;
    private Guid _workspace;

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        _kit?.Dispose();
        return Task.CompletedTask;
    }

    private async Task StartAsync()
    {
        _kit = await CreatePipelineAsync(new PipelineOptions
        {
            Claude = new FakeClaudeOptions
            {
                Fixtures = ["etapa-pesquisa.jsonl", "etapa-plano.jsonl", "etapa-codigo.jsonl", "etapa-plano.jsonl", "etapa-codigo.jsonl"],
                Hook = Hook
            }
        });
        (_repo, _) = GitTestHelper.InitRepositoryWithRemote(_kit.Temp.Combine("kerdos"), _kit.Temp.Combine("remoto.git"));
        var response = await _kit.Client.PostAsJsonAsync("/api/v1/workspaces", new { name = "Kerdos" + Guid.NewGuid().ToString("N")[..4], path = _repo });
        _workspace = (await ReadAsync(response)).GetProperty("id").GetGuid();
    }

    private static Dictionary<string, object?> WithPush(Dictionary<string, object?> step)
    {
        step["permissions"] = new
        {
            writeFiles = true, deleteFiles = false, webAccess = false, allowedSites = Array.Empty<string>(),
            allowedCommands = new[] { "git", "gh" }, allowedMcpServers = Array.Empty<string>(), pushCode = true
        };
        return step;
    }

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

    private string[] Branches() => GitTestHelper.Run(_repo, "branch", "--list", "noctua/*", "--format=%(refname:short)")
        .Split('\n', StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public async Task Resuming_from_the_plan_never_calls_claude_for_the_research_and_opens_a_new_branch_with_the_redo_suffix()
    {
        await StartAsync();
        var automation = await _kit.CreateAutomationAsync("Novas features", steps:
        [
            Step("pesquisa", "Pesquise metas.", "WebResearch", to: "plano"),
            Step("plano", "Planeje com base em: {etapas.pesquisa.resumo}", "Planning", to: "codigo"),
            WithPush(Step("codigo", "Implemente conforme o plano:\n{etapas.plano.plano}", "Code", workspaceId: _workspace))
        ]);
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var original = (await _kit.SendAsync(new RunNowCommand(automation, new RunAutomationRequest(null)))).Value;
        var first = await RunToEndAsync(original.Id);
        Assert.Equal(RunState.Completed, first.State);
        Assert.Equal(3, _kit.Claude!.CallCount);
        var firstBranch = first.Steps.Single(s => s.StepKey == "codigo").Details!.Artifacts!.Branch!;
        Assert.Matches(new Regex(@"^noctua/novas-features/2026-12-\d\d-\d{4}$"), firstBranch);

        _kit.Clock.Advance(TimeSpan.FromMinutes(5));
        var resumed = (await _kit.SendAsync(new ResumeRunCommand(
            original.Id, new ResumeRequest("plano", "Planeje com foco em acessibilidade, a partir de: {etapas.pesquisa.resumo}")))).Value;
        var second = await RunToEndAsync(resumed.Id);

        Assert.Equal(RunState.Completed, second.State);

        // Só plano e código foram ao Claude: 3 chamadas da original + 2 da retomada, e nenhuma delas é de pesquisa.
        Assert.Equal(5, _kit.Claude.CallCount);
        Assert.Contains("Planeje com foco em acessibilidade, a partir de: Dois itens relevantes sobre metas.", _kit.Claude.StandardInputOf(4));
        Assert.DoesNotContain("Pesquise metas.", _kit.Claude.StandardInputOf(4));
        Assert.DoesNotContain("Pesquise metas.", _kit.Claude.StandardInputOf(5));
        Assert.Equal(["pesquisa", "plano", "codigo"], second.Steps.OrderBy(s => s.StartedAtUtc).Select(s => s.StepKey));
        Assert.Equal(StepRunState.Reused, second.Steps.Single(s => s.StepKey == "pesquisa").State);
        Assert.Equal(original.Id, second.Steps.Single(s => s.StepKey == "pesquisa").ReusedFromRunId);
        Assert.Null(second.Steps.Single(s => s.StepKey == "pesquisa").Details!.Usage);

        // A refação usa uma branch própria com o sufixo -r2 e deixa a da execução original intacta.
        var secondBranch = second.Steps.Single(s => s.StepKey == "codigo").Details!.Artifacts!.Branch!;
        Assert.Matches(new Regex(@"^noctua/novas-features/2026-12-\d\d-\d{4}-r2$"), secondBranch);
        Assert.NotEqual(firstBranch, secondBranch);
        Assert.Contains(firstBranch, Branches());
        Assert.Contains(secondBranch, Branches());
        Assert.Equal("1", GitTestHelper.Run(_repo, "rev-list", "--count", $"main..{firstBranch}"));
        Assert.Equal("1", GitTestHelper.Run(_repo, "rev-list", "--count", $"main..{secondBranch}"));
    }

    [Fact]
    public async Task A_second_resume_of_the_same_step_gets_the_next_redo_suffix()
    {
        await StartAsync();
        var automation = await _kit.CreateAutomationAsync("Novas features", steps:
        [
            Step("plano", "Planeje.", "Planning", to: "codigo"),
            WithPush(Step("codigo", "Implemente.", "Code", workspaceId: _workspace))
        ]);
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        var original = (await _kit.SendAsync(new RunNowCommand(automation, new RunAutomationRequest(null)))).Value;
        await RunToEndAsync(original.Id);

        string[] suffixes = [];
        var from = original.Id;
        foreach (var _ in new[] { 1, 2 })
        {
            _kit.Clock.Advance(TimeSpan.FromMinutes(5));
            var resumed = (await _kit.SendAsync(new ResumeRunCommand(from, new ResumeRequest("codigo")))).Value;
            var run = await RunToEndAsync(resumed.Id);
            Assert.Equal(RunState.Completed, run.State);
            suffixes = [.. suffixes, Regex.Match(run.Steps.Single(s => s.StepKey == "codigo" && s.State != StepRunState.Reused).Details!.Artifacts!.Branch!, @"-r\d+$").Value];
            from = resumed.Id;
        }

        Assert.Equal(["-r2", "-r3"], suffixes);
    }
}
