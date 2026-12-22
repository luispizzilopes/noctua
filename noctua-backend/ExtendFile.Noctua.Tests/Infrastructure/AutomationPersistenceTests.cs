using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Automation;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Organization.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.EntityFrameworkCore;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Repositório de automações sobre SQLite real em arquivo temporário.</summary>
public class AutomationPersistenceTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private string DatabasePath => _temp.Combine("noctua.db");

    public void Dispose() => _temp.Dispose();

    private static AutomationDocument Rich(string name = "Novas features do Kerdos") => Doc(name,
        steps:
        [
            Step("pesquisa", "Pesquisa", "Pesquise {tema}.", ActionType.WebResearch,
                fields: [new ReturnField("features", ReturnFieldType.TextList), new ReturnField("relevancia", ReturnFieldType.Number, 0, 10)],
                links:
                [
                    new LinkDocument("plano", Condition.OnField("relevancia", ConditionOperator.GreaterThanOrEqual, "7"), new LinkTiming(DelayMinutes: 30), true),
                    new LinkDocument("ideia", Condition.Otherwise, new LinkTiming(StartAt: "02:00"))
                ]),
            Step("plano", "Plano", "Planeje {etapas.pesquisa.resumo}.", ActionType.Planning, links: [Link("resumo")],
                repeat: new RepeatSettings("pesquisa", "features", 3, "plano")),
            Step("ideia", "Ideia", "Registre.", links: [Link("resumo")]),
            Step("resumo", "Resumo", "Resuma.")
        ],
        triggers:
        [
            Every(30),
            new TriggerDocument(new Schedule(TriggerType.FixedTimes, Times: ["01:00", "13:00"], DaysOfWeek: [DayOfWeek.Monday]), TimeZoneId: "America/Sao_Paulo",
                StartsAtUtc: Now, EndsAtUtc: Now.AddDays(90), MaxRuns: 20),
            new TriggerDocument(new Schedule(TriggerType.Cron, CronExpression: "0 7 1-7 * MON")),
            Manual()
        ],
        variables: [new("tema", "finanças", "Assunto")],
        settings: new SettingsDocument(TaskCreationMode.PerStep, [new(TaskRunState.Failed, ColumnId)], MissedRunPolicy.RunAll, OverlapPolicy.Queue,
            AutomationPriority.High, 12, 10, 25.5m, true)) with
    {
        Description = "Pesquisa novas features",
        Tags = ["kerdos", "finanças"],
        ModelProfileId = ProfileId
    };

    private async Task<Guid> SaveAsync(AutomationDocument document)
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var automation = Create(document);
        await unitOfWork.AutomationRepository.AddAsync(automation);
        await unitOfWork.CommitAsync();
        await context.DisposeAsync();
        return automation.Id;
    }

    [Fact]
    public async Task The_whole_definition_survives_a_round_trip_unchanged()
    {
        var (writer, writerUnitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var automation = Create(Rich());
        var expected = AutomationSnapshots.Serialize(automation.ToDocument());
        await writerUnitOfWork.AutomationRepository.AddAsync(automation);
        await writerUnitOfWork.CommitAsync();
        await writer.DisposeAsync();

        var (reader, readerUnitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var loaded = await readerUnitOfWork.AutomationRepository.GetByIdAsync(automation.Id);

        Assert.NotNull(loaded);
        Assert.Equal(expected, AutomationSnapshots.Serialize(loaded.ToDocument()));
        Assert.Equal(4, loaded.Steps.Count);
        Assert.Equal(4, loaded.Triggers.Count);
        Assert.Equal(4, loaded.Links.Count);
        Assert.Equal(AutomationStatus.Draft, loaded.Status);
        Assert.Equal(DateTimeKind.Utc, loaded.CreatedAtUtc.Kind);
        Assert.Equal(25.5m, loaded.MaxCostPerMonth);
        Assert.Equal(1, loaded.Version);
        await reader.DisposeAsync();
    }

    [Fact]
    public async Task Enums_and_json_values_are_stored_as_readable_text()
    {
        await SaveAsync(Rich());

        var (context, _, _) = TestFactories.UnitOfWork(DatabasePath);
        Assert.Equal(["Draft"], await context.Database.SqlQueryRaw<string>("SELECT Status AS Value FROM Automations").ToListAsync());
        Assert.Contains("WebResearch", await context.Database.SqlQueryRaw<string>("SELECT ActionType AS Value FROM Steps").ToListAsync());
        var permissions = await context.Database.SqlQueryRaw<string>("SELECT Permissions AS Value FROM Steps WHERE \"Key\" = 'pesquisa'").SingleAsync();
        Assert.Contains("\"webAccess\":true", permissions);
        var types = await context.Database.SqlQueryRaw<string>("SELECT Type AS Value FROM Triggers").ToListAsync();
        Assert.Contains("FixedTimes", types);
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Editing_replaces_steps_links_triggers_tags_and_columns_and_the_result_is_what_was_saved()
    {
        var id = await SaveAsync(Rich());

        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var automation = (await unitOfWork.AutomationRepository.GetByIdAsync(id))!;
        var before = automation.ToDocument();
        // "ideia" e "resumo" saem; "extra" entra; a pesquisa passa a ligar só ao plano.
        var research = before.Steps![0] with { Instruction = "Pesquise melhor.", Links = [new LinkDocument("plano")] };
        var plan = before.Steps[1] with { Links = [new LinkDocument("extra")] };
        var extra = new StepDocument("extra", "Extra", "Nova etapa.", ActionType.Free);
        var edited = before with
        {
            Name = "Renomeada",
            Tags = ["novo"],
            Steps = [research, plan, extra],
            Triggers = [before.Triggers![1], new TriggerDocument(new Schedule(TriggerType.Manual))],
            Settings = before.Settings! with { EntryColumns = [] }
        };
        var applied = automation.Update(edited, Rules());
        Assert.False(applied.IsError, applied.IsError ? string.Join("; ", applied.Errors.Select(e => $"{e.Code}: {e.Description}")) : "");
        var expected = AutomationSnapshots.Serialize(automation.ToDocument());
        await unitOfWork.CommitAsync();
        await context.DisposeAsync();

        var (reader, readerUnitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var loaded = (await readerUnitOfWork.AutomationRepository.GetByIdAsync(id))!;

        Assert.Equal(expected, AutomationSnapshots.Serialize(loaded.ToDocument()));
        Assert.Equal("Renomeada", loaded.Name);
        Assert.Equal(3, loaded.Steps.Count);
        Assert.Equal(2, loaded.Links.Count);
        Assert.Equal(2, loaded.Triggers.Count);
        Assert.Equal(["novo"], loaded.ToDocument().Tags);
        Assert.Empty(loaded.EntryColumns);
        Assert.Equal(2, loaded.Version);
        Assert.Equal(["pesquisa", "plano", "extra"], loaded.Steps.OrderBy(s => s.Position).Select(s => s.Key).ToArray());
        await reader.DisposeAsync();
    }

    [Fact]
    public async Task Surviving_steps_and_triggers_keep_their_identity_across_saves()
    {
        var id = await SaveAsync(Rich());
        var (reader, readerUnitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var original = (await readerUnitOfWork.AutomationRepository.GetByIdAsync(id))!.ToDocument();
        await reader.DisposeAsync();

        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var automation = (await unitOfWork.AutomationRepository.GetByIdAsync(id))!;
        automation.Update(original with { Steps = original.Steps!.Select(s => s with { Instruction = s.Instruction + " (editada)" }).ToList() }, Rules());
        await unitOfWork.CommitAsync();
        await context.DisposeAsync();

        var (final, finalUnitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var after = (await finalUnitOfWork.AutomationRepository.GetByIdAsync(id))!.ToDocument();
        Assert.Equal(original.Steps!.Select(s => s.Id), after.Steps!.Select(s => s.Id));
        Assert.Equal(original.Triggers!.Select(t => t.Id), after.Triggers!.Select(t => t.Id));
        await final.DisposeAsync();
    }

    [Fact]
    public async Task Pendencies_survive_a_round_trip_and_resolving_one_removes_only_its_row()
    {
        var (writer, writerUnit, _) = TestFactories.UnitOfWork(DatabasePath);
        var automation = Create(Doc(steps: [Step("a", instruction: "Use {segredos.TOKEN}.", links: [Link("b")]), Step("b", type: ActionType.Code)]));
        automation.SetPendencies(
        [
            new ExtendFile.Noctua.Domain.Modules.Automation.Entities.PendencySpec(PendencyKind.Workspace, "Kerdos",
                ExtendFile.Noctua.Domain.Modules.Workspace.Enums.WorkspaceKind.Repository, ["b"]),
            new ExtendFile.Noctua.Domain.Modules.Automation.Entities.PendencySpec(PendencyKind.Secret, "TOKEN", null, ["a"])
        ], Now);
        await writerUnit.AutomationRepository.AddAsync(automation);
        await writerUnit.CommitAsync();
        await writer.DisposeAsync();

        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var loaded = (await unitOfWork.AutomationRepository.GetByIdAsync(automation.Id))!;
        Assert.Equal(["TOKEN", "Kerdos"], loaded.Pendencies.Select(p => p.Key).OrderByDescending(k => k).ToArray());
        var workspace = loaded.Pendencies.Single(p => p.Kind == PendencyKind.Workspace);
        Assert.Equal(["b"], workspace.StepKeys);
        Assert.Equal(ExtendFile.Noctua.Domain.Modules.Workspace.Enums.WorkspaceKind.Repository, workspace.Expects);

        loaded.ResolveWorkspacePendency(workspace.Id, RepoId, Rules().Workspaces[RepoId], Now);
        await unitOfWork.CommitAsync();
        await context.DisposeAsync();

        var (reader, readerUnit, _) = TestFactories.UnitOfWork(DatabasePath);
        var after = (await readerUnit.AutomationRepository.GetByIdAsync(automation.Id))!;
        Assert.Equal("TOKEN", Assert.Single(after.Pendencies).Key);
        Assert.Equal(RepoId, after.Steps.Single(s => s.Key == "b").WorkspaceId);
        await reader.DisposeAsync();
    }

    [Fact]
    public async Task Concurrent_edits_collide_on_the_version()
    {
        var id = await SaveAsync(Doc());
        var (a, aUnit, _) = TestFactories.UnitOfWork(DatabasePath);
        var (b, bUnit, _) = TestFactories.UnitOfWork(DatabasePath);
        var first = (await aUnit.AutomationRepository.GetByIdAsync(id))!;
        var second = (await bUnit.AutomationRepository.GetByIdAsync(id))!;

        first.Update(Doc(steps: [Step("a")], variables: [new("x")]), Rules());
        second.Update(Doc(steps: [Step("b")], variables: [new("y")]), Rules(now: Now.AddMinutes(1)));
        await aUnit.CommitAsync();

        await Assert.ThrowsAsync<ExtendFile.Noctua.Domain.Exceptions.ConcurrencyConflictException>(() => bUnit.CommitAsync());
        await a.DisposeAsync();
        await b.DisposeAsync();
    }

    [Fact]
    public async Task Name_is_unique_ignoring_case_among_non_deleted_automations_only()
    {
        var id = await SaveAsync(Doc("Pesquisa"));
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);

        Assert.True(await unitOfWork.AutomationRepository.ExistsByNameAsync("PESQUISA"));
        Assert.False(await unitOfWork.AutomationRepository.ExistsByNameAsync("PESQUISA", excludeId: id));

        var duplicate = Create(Doc("pesquisa"));
        await unitOfWork.AutomationRepository.AddAsync(duplicate);
        await Assert.ThrowsAsync<DbUpdateException>(() => unitOfWork.CommitAsync());
        await context.DisposeAsync();

        // Excluída (histórico mantido), o nome fica livre.
        var (second, secondUnit, _) = TestFactories.UnitOfWork(DatabasePath);
        (await secondUnit.AutomationRepository.GetByIdAsync(id))!.MarkDeleted(Now);
        await secondUnit.CommitAsync();
        Assert.False(await secondUnit.AutomationRepository.ExistsByNameAsync("Pesquisa"));
        Assert.Null(await secondUnit.AutomationRepository.GetByIdAsync(id));
        await secondUnit.AutomationRepository.AddAsync(Create(Doc("Pesquisa")));
        await secondUnit.CommitAsync();
        await second.DisposeAsync();
    }

    [Fact]
    public async Task Versions_are_stored_listed_newest_first_and_numbers_are_unique()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var automation = CreateActive();
        await unitOfWork.AutomationRepository.AddAsync(automation);
        await unitOfWork.AutomationRepository.AddVersionAsync(automation.RecordVersion(AutomationSnapshots.Serialize(automation.ToDocument()), Now));
        await unitOfWork.AutomationRepository.AddVersionAsync(automation.RecordVersion(AutomationSnapshots.Serialize(automation.ToDocument() with { Description = "v2" }), Now.AddHours(1)));
        await unitOfWork.CommitAsync();
        await context.DisposeAsync();

        var (reader, readerUnit, _) = TestFactories.UnitOfWork(DatabasePath);
        var versions = await readerUnit.AutomationRepository.ListVersionsAsync(automation.Id);
        var second = await readerUnit.AutomationRepository.GetVersionAsync(automation.Id, 2);

        Assert.Equal([2, 1], versions.Select(v => v.Number).ToArray());
        Assert.Contains("\"description\":\"v2\"", second!.SnapshotJson);
        Assert.Null(await readerUnit.AutomationRepository.GetVersionAsync(automation.Id, 3));
        Assert.Equal(2, (await readerUnit.AutomationRepository.GetByIdAsync(automation.Id))!.CurrentVersion);
        await reader.DisposeAsync();
    }

    [Fact]
    public async Task Removing_an_automation_takes_its_children_and_versions_with_it()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var automation = CreateActive(Rich());
        await unitOfWork.AutomationRepository.AddAsync(automation);
        await unitOfWork.AutomationRepository.AddVersionAsync(automation.RecordVersion("{}", Now));
        await unitOfWork.CommitAsync();

        unitOfWork.AutomationRepository.Remove(automation);
        await unitOfWork.CommitAsync();

        string[] counts =
        [
            "SELECT COUNT(*) AS Value FROM Automations", "SELECT COUNT(*) AS Value FROM Steps", "SELECT COUNT(*) AS Value FROM StepLinks",
            "SELECT COUNT(*) AS Value FROM Triggers", "SELECT COUNT(*) AS Value FROM AutomationTags",
            "SELECT COUNT(*) AS Value FROM AutomationEntryColumns", "SELECT COUNT(*) AS Value FROM AutomationVersions"
        ];
        foreach (var count in counts)
            Assert.Equal(0, await context.Database.SqlQueryRaw<int>(count).SingleAsync());
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Listing_filters_by_status_tag_and_name_and_paginates_by_name()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        // Como no caso de uso real, as automações compartilham as etiquetas cadastradas (uma por nome normalizado).
        var registry = new Dictionary<string, Tag>();
        foreach (var name in new[] { "kerdos", "pesquisa", "finanças" })
            registry[TagName.Normalize(name)] = Tag.Create(TagName.Create(name).Value, Now);
        var rules = Rules() with { Tags = registry };
        var research = Create(Doc("Pesquisa diária") with { Tags = ["kerdos", "pesquisa"] }, rules);
        var plan = Create(Doc("Plano semanal") with { Tags = ["Kerdos"] }, rules);
        Assert.False(plan.Activate(Activation()).IsError);
        var sheet = Create(Doc("Atualizar planilha") with { Tags = ["finanças"] }, rules);
        var odd = Create(Doc("100% pronto_agora"));
        foreach (var a in new[] { research, plan, sheet, odd })
            await unitOfWork.AutomationRepository.AddAsync(a);
        await unitOfWork.CommitAsync();

        async Task<string[]> Names(AutomationFilter filter, int page = 1, int size = 20)
            => (await unitOfWork.AutomationRepository.ListAsync(filter, new PaginationParams { Page = page, PageSize = size }))
                .Items.Select(a => a.Name).ToArray();

        Assert.Equal(["100% pronto_agora", "Atualizar planilha", "Pesquisa diária", "Plano semanal"], await Names(new()));
        Assert.Equal(["Plano semanal"], await Names(new(Status: AutomationStatus.Active)));
        Assert.Equal(["Pesquisa diária", "Plano semanal"], await Names(new(Tag: "kerdos")));
        Assert.Equal(["Pesquisa diária"], await Names(new(Search: "PESQUISA")));
        // % e _ valem como texto, não como curingas do LIKE: só o nome que os contém de fato aparece.
        Assert.Equal(["100% pronto_agora"], await Names(new(Search: "100%")));
        Assert.Equal(["100% pronto_agora"], await Names(new(Search: "%")));
        Assert.Equal(["100% pronto_agora"], await Names(new(Search: "_")));
        Assert.Equal(["Pesquisa diária", "Plano semanal"], await Names(new(), page: 2, size: 2));
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Chain_graph_includes_active_and_draft_automations_but_not_archived_or_deleted_ones()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var source = Create(Doc("Origem"));
        var chained = Create(Doc("Encadeada", triggers: [new TriggerDocument(new Schedule(TriggerType.Chained, SourceAutomationId: source.Id))]),
            Rules(chain: new Dictionary<Guid, ExtendFile.Noctua.Domain.Modules.Automation.Contexts.ChainNode>
            {
                [source.Id] = new("Origem", [])
            }));
        var archived = CreateActive(Doc("Arquivada"));
        archived.Archive(Now);
        var deleted = Create(Doc("Excluída"));
        deleted.MarkDeleted(Now);
        foreach (var a in new[] { source, chained, archived, deleted })
            await unitOfWork.AutomationRepository.AddAsync(a);
        await unitOfWork.CommitAsync();

        var graph = await unitOfWork.AutomationRepository.GetChainGraphAsync();

        Assert.Equal(new[] { chained.Id, source.Id }.Order(), graph.Keys.Order());
        Assert.Equal([source.Id], graph[chained.Id].Sources);
        Assert.Empty(graph[source.Id].Sources);
        await context.DisposeAsync();
    }
}
