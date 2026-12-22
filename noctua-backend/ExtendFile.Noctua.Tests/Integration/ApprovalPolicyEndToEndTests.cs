using System.Net.Http.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.ExpireApprovals;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Execution.Responses;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>
/// Política de aprovação ponta a ponta (RN-S26, RN-S27): pipeline real, CLI falso e, para a etapa de código, repositório git
/// temporário com remoto local e <c>gh</c> falso.
/// </summary>
public class ApprovalPolicyEndToEndTests : IAsyncLifetime
{
    private RunEngineKit _kit = null!;

    public Task InitializeAsync() => Task.CompletedTask;

    public Task DisposeAsync()
    {
        _kit?.Dispose();
        return Task.CompletedTask;
    }

    private static Dictionary<string, object?> With(Dictionary<string, object?> step, string key, object? value)
    {
        step[key] = value;
        return step;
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

    private async Task<Guid> StartRunAsync(Guid automationId)
    {
        _kit.Clock.Advance(TimeSpan.FromMinutes(1));
        return (await _kit.SendAsync(new RunNowCommand(automationId, new RunAutomationRequest(null)))).Value.Id;
    }

    [Fact]
    public async Task A_research_step_follows_on_its_own_when_nobody_answers_before_the_deadline()
    {
        _kit = await CreatePipelineAsync(new PipelineOptions
        {
            Claude = new FakeClaudeOptions { Fixtures = ["etapa-resumo.jsonl", "etapa-resumo.jsonl"] }
        });
        var research = With(Step("pesquisa", "Pesquise o que há de novo."), "links",
            new object[] { new { to = "resumo", requiresApproval = true, approvalPolicy = new { onExpire = "Continue" } } });
        var id = await _kit.CreateAutomationAsync(steps: [research, Step("resumo", "Resuma a pesquisa.")]);
        var runId = await StartRunAsync(id);

        var parked = await AdvanceUntilParkedAsync(runId);
        Assert.Equal(RunState.AwaitingApproval, parked.State);
        Assert.Equal(["pesquisa"], parked.Steps.Select(s => s.StepKey));

        _kit.Clock.Advance(TimeSpan.FromHours(24));
        var expired = (await _kit.SendAsync(new ExpireApprovalsCommand())).Value;
        Assert.Equal(new ExpireApprovalsResult(0, 0, 1), expired);

        var finished = await AdvanceUntilParkedAsync(runId);

        Assert.Equal(RunState.Completed, finished.State);
        Assert.Equal(["pesquisa", "resumo"], finished.Steps.Select(s => s.StepKey));
        var approval = Assert.Single(finished.Approvals);
        Assert.Equal(ApprovalDecision.AutoApproved, approval.Decision);
        Assert.Equal("prazo vencido", approval.Comment);
    }

    [Fact]
    public async Task A_code_step_never_runs_when_the_approval_expires()
    {
        _kit = await CreatePipelineAsync(new PipelineOptions
        {
            Claude = new FakeClaudeOptions { Fixtures = ["etapa-resumo.jsonl", "etapa-codigo.jsonl"] }
        });
        var (repo, remote) = GitTestHelper.InitRepositoryWithRemote(_kit.Temp.Combine("kerdos"), _kit.Temp.Combine("remoto.git"));
        var workspace = (await ReadAsync(await _kit.Client.PostAsJsonAsync("/api/v1/workspaces", new { name = "Kerdos", path = repo })))
            .GetProperty("id").GetGuid();

        var research = With(Step("pesquisa", "Pesquise o que há de novo."), "links",
            new object[] { new { to = "implementar", requiresApproval = true } });
        var implement = Step("implementar", "Implemente a feature.", "Code", workspaceId: workspace);
        implement["permissions"] = new
        {
            writeFiles = true, deleteFiles = false, webAccess = false, allowedSites = Array.Empty<string>(),
            allowedCommands = new[] { "git", "gh" }, allowedMcpServers = Array.Empty<string>(), pushCode = true
        };
        var id = await _kit.CreateAutomationAsync(steps: [research, implement]);
        var runId = await StartRunAsync(id);
        var mainBefore = GitTestHelper.Run(repo, "rev-parse", "main");

        var parked = await AdvanceUntilParkedAsync(runId);
        Assert.Equal(RunState.AwaitingApproval, parked.State);

        _kit.Clock.Advance(TimeSpan.FromHours(24));
        Assert.Equal(new ExpireApprovalsResult(1, 0, 0), (await _kit.SendAsync(new ExpireApprovalsCommand())).Value);

        var finished = await _kit.GetRunAsync(runId);
        Assert.Equal(RunState.Expired, finished.State);
        Assert.Equal(["pesquisa"], finished.Steps.Select(s => s.StepKey));
        Assert.Equal(0, _kit.Gh!.CallCount);
        Assert.Empty(GitTestHelper.Run(remote, "for-each-ref", "--format=%(refname)", "refs/heads/noctua"));
        Assert.Equal(mainBefore, GitTestHelper.Run(repo, "rev-parse", "main"));
    }

    [Fact]
    public async Task Saving_a_follow_policy_towards_the_code_step_is_refused()
    {
        _kit = await CreatePipelineAsync(new PipelineOptions { Claude = new FakeClaudeOptions { Fixtures = ["etapa-resumo.jsonl"] } });
        var research = With(Step("pesquisa", "Pesquise."), "links",
            new object[] { new { to = "implementar", requiresApproval = true, approvalPolicy = new { onExpire = "Continue" } } });
        var implement = Step("implementar", "Implemente.", "Code");
        var board = await _kit.CreateBoardAsync();

        var response = await _kit.Client.PostAsJsonAsync("/api/v1/automations", new
        {
            name = "Código sem aprovação",
            steps = new object[] { research, implement },
            triggers = new[] { new { schedule = new { type = "Manual" } } },
            destination = new { kind = "Board", id = board }
        });

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("approvalPolicy.onExpire", await response.Content.ReadAsStringAsync());
    }
}
