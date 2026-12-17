using System.Net.Http.Json;
using System.Text.Json;
using ExtendFile.Noctua.Application.Modules.Execution.Commands.RunNow;
using ExtendFile.Noctua.Application.Modules.Execution.Requests;
using ExtendFile.Noctua.Application.Modules.Notification.Commands;
using ExtendFile.Noctua.BackgroundJobs;
using ExtendFile.Noctua.BackgroundJobs.Execution;
using ExtendFile.Noctua.Domain.Interfaces.Logger;
using ExtendFile.Noctua.Domain.Modules.Execution.Enums;
using ExtendFile.Noctua.Domain.Modules.Execution.Services;
using ExtendFile.Noctua.Domain.Modules.Execution.ValueObjects;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.Extensions.DependencyInjection;
using static ExtendFile.Noctua.Tests.Support.RunEngineKit;

namespace ExtendFile.Noctua.Tests.Integration;

/// <summary>Resumo do fim do silêncio (RN-N08) e resumo diário (RN-N12), sempre uma vez só.</summary>
public class NotificationDigestTests : IAsyncLifetime
{
    private static DateTime U(int day, int hour, int minute = 0) => new(2026, 12, day, hour, minute, 0, DateTimeKind.Utc);

    private RunEngineKit _kit = null!;

    public async Task InitializeAsync()
    {
        _kit = await CreateAsync();
        _kit.Clock.Set(U(16, 12));
    }

    public Task DisposeAsync()
    {
        _kit.Dispose();
        return Task.CompletedTask;
    }

    private async Task SetSettingsAsync(bool quiet = false, bool digest = false, string digestTime = "08:00", object? destination = null)
    {
        var body = new Dictionary<string, object?>
        {
            ["timeZoneId"] = "UTC",
            ["limits"] = new { minIntervalMinutes = 5, maxConcurrentRuns = 2, maxRetries = 3, failuresToSuspend = 5, maxItemsPerRepeat = 20, maxRedoCount = 3, approvalDeadlineHours = 24 },
            ["retention"] = new { logDays = 90, notificationDays = 30 },
            ["quietHours"] = new { enabled = quiet, start = "23:00", end = "07:00" },
            ["dailyDigest"] = destination is null
                ? new { enabled = digest, time = digestTime, destinationKind = (string?)null, destinationId = (Guid?)null }
                : destination,
            ["osAlerts"] = false
        };
        await ReadAsync(await _kit.Client.PutAsJsonAsync("/api/v1/settings", body));
    }

    private async Task<BuildDigestResult> BuildAsync(DateTime now)
    {
        _kit.Clock.Set(now);
        var result = await _kit.SendAsync(new BuildDigestCommand());
        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
        return result.Value;
    }

    private async Task<List<JsonElement>> NotificationsAsync(string type)
    {
        var page = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/notifications?pageSize=100&type={type}"));
        return page.GetProperty("items").EnumerateArray().ToList();
    }

    private async Task FailAtAsync(DateTime when, string name = "Madrugada")
    {
        _kit.Clock.Set(when);
        _kit.Executor.Script("pesquisa", StepOutcome.Failed(new StepFailure(FailureKind.Configuration, "quebrou")));
        var id = await _kit.CreateAutomationAsync(name + when.Ticks, steps: [Step("pesquisa", maxRetries: 0)]);
        var created = await _kit.SendAsync(new RunNowCommand(id, new RunAutomationRequest(null)));
        await _kit.AdvanceAsync(created.Value.Id);
    }

    // ---------- fim do silêncio (RN-N08)

    [Fact]
    public async Task What_arrived_during_the_quiet_hours_becomes_one_summary_when_they_end()
    {
        await SetSettingsAsync(quiet: true);
        await FailAtAsync(U(17, 3));

        Assert.False((await BuildAsync(U(17, 6, 59))).QuietSummaryCreated);   // ainda em silêncio
        Assert.Empty(await NotificationsAsync("QuietSummary"));

        Assert.True((await BuildAsync(U(17, 7, 0))).QuietSummaryCreated);

        var summary = Assert.Single(await NotificationsAsync("QuietSummary"));
        Assert.Contains("1 falha", summary.GetProperty("message").GetString());
        Assert.Contains("23:00–07:00", summary.GetProperty("message").GetString());
        Assert.Equal("Low", summary.GetProperty("priority").GetString());
    }

    [Fact]
    public async Task The_quiet_summary_is_never_duplicated_by_the_next_ticks_nor_by_a_restart()
    {
        await SetSettingsAsync(quiet: true);
        await FailAtAsync(U(17, 3));

        await BuildAsync(U(17, 7, 0));
        var again = await BuildAsync(U(17, 7, 1));
        var later = await BuildAsync(U(17, 12));
        using var restarted = await RestartAsync(_kit);
        restarted.Clock.Set(U(17, 13));
        await restarted.SendAsync(new BuildDigestCommand());

        Assert.False(again.QuietSummaryCreated);
        Assert.False(later.QuietSummaryCreated);
        Assert.Single(await NotificationsAsync("QuietSummary"));
    }

    [Fact]
    public async Task A_quiet_period_with_nothing_in_it_creates_no_summary()
    {
        await SetSettingsAsync(quiet: true);

        Assert.False((await BuildAsync(U(17, 8))).QuietSummaryCreated);
        Assert.Empty(await NotificationsAsync("QuietSummary"));
    }

    [Fact]
    public async Task Only_what_arrived_inside_the_period_is_summarized_and_each_period_gets_its_own_summary()
    {
        await SetSettingsAsync(quiet: true);
        await FailAtAsync(U(16, 20, 0), "Tarde");   // fora do silêncio
        await FailAtAsync(U(17, 3), "Primeira madrugada");
        await BuildAsync(U(17, 8));
        await FailAtAsync(U(18, 1), "Segunda madrugada");
        await FailAtAsync(U(18, 5), "Segunda madrugada B");

        await BuildAsync(U(18, 8));

        var summaries = await NotificationsAsync("QuietSummary");
        Assert.Equal(2, summaries.Count);
        Assert.Contains("2 falha", summaries[0].GetProperty("message").GetString());   // a mais recente: só a segunda madrugada
        Assert.Contains("1 falha", summaries[1].GetProperty("message").GetString());   // a primeira não levou a falha da tarde
    }

    [Fact]
    public async Task The_summaries_themselves_are_not_counted_in_the_next_summary()
    {
        await SetSettingsAsync(quiet: true, digest: true, digestTime: "05:00");
        await FailAtAsync(U(17, 3));
        await BuildAsync(U(17, 5, 0));   // resumo diário às 05:00, ainda dentro do silêncio

        await BuildAsync(U(17, 8));

        var summary = Assert.Single(await NotificationsAsync("QuietSummary"));
        Assert.DoesNotContain("resumo", summary.GetProperty("message").GetString()!, StringComparison.OrdinalIgnoreCase);
    }

    // ---------- resumo diário (RN-N12)

    [Fact]
    public async Task The_daily_summary_comes_at_the_configured_time_with_runs_prs_approvals_and_usage()
    {
        await SetSettingsAsync(digest: true);
        var details = new StepRunDetails(
            Usage: new StepUsage(1000, 1200, 340, 0, 0, null), Artifacts: new StepArtifacts([], [], "noctua/x", "https://github.com/acme/kerdos/pull/42"));
        _kit.Clock.Set(U(16, 18));
        _kit.Executor.Script("pesquisa", StepOutcome.Succeeded(new StepOutput("ok"), details));
        var good = await _kit.CreateAutomationAsync("Boa", steps: [Step("pesquisa")]);
        await _kit.AdvanceAsync((await _kit.SendAsync(new RunNowCommand(good, new RunAutomationRequest(null)))).Value.Id);
        await FailAtAsync(U(16, 19), "Ruim");
        var waiting = await _kit.CreateAutomationAsync("Esperando", steps:
            [new Dictionary<string, object?>(Step("pesquisa")) { ["links"] = new object[] { new { to = "plano", requiresApproval = true } } }, Step("plano")]);
        await _kit.AdvanceAsync((await _kit.SendAsync(new RunNowCommand(waiting, new RunAutomationRequest(null)))).Value.Id);

        Assert.False((await BuildAsync(U(17, 7, 59))).DailySummaryCreated);
        Assert.True((await BuildAsync(U(17, 8, 0))).DailySummaryCreated);

        var summary = Assert.Single(await NotificationsAsync("DailySummary"));
        var message = summary.GetProperty("message").GetString()!;
        Assert.Contains("1 concluída", message);
        Assert.Contains("1 falhou", message);
        Assert.Contains("PRs abertos: 1", message);
        Assert.Contains("Aprovações pendentes: 1", message);
        Assert.Contains("1.540 tokens", message);
        Assert.Equal("Resumo diário — 17/12", summary.GetProperty("title").GetString());
    }

    [Fact]
    public async Task The_daily_summary_is_generated_once_per_day()
    {
        await SetSettingsAsync(digest: true);

        await BuildAsync(U(17, 8));
        var tickLater = await BuildAsync(U(17, 8, 1));
        var evening = await BuildAsync(U(17, 20));
        var nextDay = await BuildAsync(U(18, 8));

        Assert.False(tickLater.DailySummaryCreated);
        Assert.False(evening.DailySummaryCreated);
        Assert.True(nextDay.DailySummaryCreated);
        Assert.Equal(2, (await NotificationsAsync("DailySummary")).Count);
    }

    [Fact]
    public async Task A_summary_missed_because_the_machine_was_off_is_generated_when_it_comes_back()
    {
        await SetSettingsAsync(digest: true);

        var result = await BuildAsync(U(17, 15));

        Assert.True(result.DailySummaryCreated);
    }

    [Fact]
    public async Task With_the_summary_turned_off_nothing_is_created()
    {
        await SetSettingsAsync(digest: false);

        Assert.False((await BuildAsync(U(17, 9))).DailySummaryCreated);
    }

    [Fact]
    public async Task A_quiet_day_says_so()
    {
        await SetSettingsAsync(digest: true);

        await BuildAsync(U(17, 8));

        Assert.Contains("Nenhuma execução terminou", (await NotificationsAsync("DailySummary")).Single().GetProperty("message").GetString());
    }

    [Fact]
    public async Task With_a_destination_the_summary_also_becomes_a_task_with_the_same_content()
    {
        var list = await _kit.CreateTodoListAsync("Pessoal");
        await SetSettingsAsync(destination: new { enabled = true, time = "08:00", destinationKind = "TodoList", destinationId = list });
        await FailAtAsync(U(16, 19), "Ruim");

        await BuildAsync(U(17, 8));

        var summary = Assert.Single(await NotificationsAsync("DailySummary"));
        var items = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/todo-lists/{list}/items?includeCompleted=true"));
        var item = Assert.Single(items.GetProperty("items").EnumerateArray());
        Assert.Equal(summary.GetProperty("title").GetString(), item.GetProperty("title").GetString());
        Assert.Equal(summary.GetProperty("message").GetString(), item.GetProperty("summary").GetString());
        Assert.Equal("Pending", item.GetProperty("status").GetString());

        await BuildAsync(U(17, 8, 5));
        Assert.Single((await ReadAsync(await _kit.Client.GetAsync($"/api/v1/todo-lists/{list}/items?includeCompleted=true"))).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task With_a_board_destination_the_summary_lands_in_the_first_column()
    {
        var (board, columns) = await _kit.CreateBoardWithColumnsAsync("A fazer", "Feito");
        await SetSettingsAsync(destination: new { enabled = true, time = "08:00", destinationKind = "Board", destinationId = board });

        await BuildAsync(U(17, 8));

        var cards = await ReadAsync(await _kit.Client.GetAsync($"/api/v1/boards/{board}/cards?pageSize=10"));
        var card = Assert.Single(cards.GetProperty("items").EnumerateArray());
        Assert.Equal(columns["A fazer"], card.GetProperty("columnId").GetGuid());
        Assert.Contains("Resumo diário", card.GetProperty("title").GetString());
    }

    [Fact]
    public async Task A_destination_that_no_longer_exists_keeps_the_summary_in_the_center_only()
    {
        var list = await _kit.CreateTodoListAsync("Pessoal");
        await SetSettingsAsync(destination: new { enabled = true, time = "08:00", destinationKind = "TodoList", destinationId = list });
        await _kit.WithScopeAsync(async sp =>
        {
            var unitOfWork = sp.GetRequiredService<ExtendFile.Noctua.Domain.Interfaces.UnitOfWork.IUnitOfWork>();
            unitOfWork.TodoListRepository.Remove((await unitOfWork.TodoListRepository.GetByIdAsync(list))!);
            await unitOfWork.CommitAsync();
            return 0;
        });

        var result = await BuildAsync(U(17, 8));

        Assert.True(result.DailySummaryCreated);
        Assert.Single(await NotificationsAsync("DailySummary"));
    }

    // ---------- 4.2 o job

    [Fact]
    public async Task The_digest_job_builds_the_summaries_on_its_own()
    {
        await SetSettingsAsync(digest: true);
        _kit.Clock.Set(U(17, 9));
        var job = new NotificationDigestJob(
            _kit.Factory.Services.GetRequiredService<IServiceScopeFactory>(),
            new BackgroundJobsSettings { NotificationDigestIntervalSeconds = 1 },
            _kit.Factory.Services.GetRequiredService<ILoggerManager>());

        await job.StartAsync(CancellationToken.None);
        var created = await ClaudeTestKit.WaitUntilAsync(
            () => NotificationsAsync("DailySummary").GetAwaiter().GetResult().Count == 1, TimeSpan.FromSeconds(15));
        await Task.Delay(2500);   // ao menos mais um tique: não pode duplicar
        await job.StopAsync(CancellationToken.None);

        Assert.True(created);
        Assert.Single(await NotificationsAsync("DailySummary"));
    }
}
