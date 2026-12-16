using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Shared.Enums;
using ExtendFile.Noctua.Infrastructure.Services.Usage;
using ExtendFile.Noctua.Tests.Support;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Verificadores de uso reais (RN-K04 e afins) sobre SQLite real: só automações Ativas e não excluídas contam.</summary>
public class AutomationUsageCheckerTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private string DatabasePath => _temp.Combine("noctua.db");

    public void Dispose() => _temp.Dispose();

    private static readonly Guid SecondProfile = Guid.NewGuid();
    private static readonly Guid SecondBoard = Guid.NewGuid();

    private static AutomationDocument Uses(string name) => Doc(name, steps:
    [
        new StepDocument("a", "Implementar", "Use {segredos.SHEETS_TOKEN} e {segredos.OUTRO}.", ActionType.Free,
            WorkspaceId: RepoId, ModelProfileId: ProfileId, DestinationOverride: new(DestinationKind.TodoList, SecondBoard))
    ], settings: new SettingsDocument(EntryColumns: [new(TaskRunState.Failed, ColumnId)])) with { ModelProfileId = SecondProfile };

    /// <summary>Contexto em que tudo o que <see cref="Uses"/> referencia existe, para a ativação passar.</summary>
    private static ActivationContext Ready()
    {
        var rules = Rules() with
        {
            Destinations = new Dictionary<Guid, DestinationInfo>
            {
                [BoardId] = new(DestinationKind.Board, "Kerdos", new HashSet<Guid> { ColumnId }),
                [SecondBoard] = new(DestinationKind.TodoList, "Pessoal", new HashSet<Guid>())
            }
        };

        return Activation(rules, secrets: ["SHEETS_TOKEN", "OUTRO"]) with
        {
            ModelProfiles = new Dictionary<Guid, ModelProfileInfo>
            {
                [ProfileId] = new("Profundo", "opus"), [SecondProfile] = new("Rápido", "haiku")
            }
        };
    }

    private async Task SeedAsync(params (string Name, bool Active, bool Deleted)[] automations)
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        foreach (var (name, active, deleted) in automations)
        {
            var automation = Create(Uses(name));
            if (active)
            {
                var activated = automation.Activate(Ready());
                Assert.False(activated.IsError, activated.IsError ? string.Join("; ", activated.Errors.Select(e => e.Description)) : "");
            }

            if (deleted)
                automation.MarkDeleted(Now);
            await unitOfWork.AutomationRepository.AddAsync(automation);
        }

        await unitOfWork.CommitAsync();
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Workspace_is_in_use_only_by_active_non_deleted_automations_and_names_are_sorted_once()
    {
        await SeedAsync(("Zeta", true, false), ("Alfa", true, false), ("Rascunho", false, false), ("Excluída", true, true));
        var (context, _, _) = TestFactories.UnitOfWork(DatabasePath);

        var names = await new WorkspaceUsageChecker(context).GetActiveAutomationNamesAsync(RepoId);

        Assert.Equal(["Alfa", "Zeta"], names);
        Assert.Empty(await new WorkspaceUsageChecker(context).GetActiveAutomationNamesAsync(Guid.NewGuid()));
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Secret_is_in_use_when_an_active_instruction_references_it()
    {
        await SeedAsync(("Ativa", true, false), ("Rascunho", false, false));
        var (context, _, _) = TestFactories.UnitOfWork(DatabasePath);
        var checker = new SecretUsageChecker(context);

        Assert.Equal(["Ativa"], await checker.GetActiveAutomationNamesAsync("SHEETS_TOKEN"));
        Assert.Equal(["Ativa"], await checker.GetActiveAutomationNamesAsync("OUTRO"));
        Assert.Empty(await checker.GetActiveAutomationNamesAsync("SHEETS"));          // prefixo de outro nome não conta
        Assert.Empty(await checker.GetActiveAutomationNamesAsync("NAO_USADO"));
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Model_profile_usage_cites_the_automation_and_the_step_when_it_is_the_steps_profile()
    {
        await SeedAsync(("Kerdos", true, false), ("Rascunho", false, false));
        var (context, _, _) = TestFactories.UnitOfWork(DatabasePath);
        var checker = new ModelProfileUsageChecker(context);

        var stepLevel = Assert.Single(await checker.GetUsagesAsync(ProfileId));
        var automationLevel = Assert.Single(await checker.GetUsagesAsync(SecondProfile));

        Assert.Equal(("Kerdos", "Implementar"), (stepLevel.AutomationName, stepLevel.StepName));
        Assert.Equal("Kerdos", automationLevel.AutomationName);
        Assert.Null(automationLevel.StepName);
        Assert.Empty(await checker.GetUsagesAsync(Guid.NewGuid()));
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Destination_is_in_use_as_the_default_destination_or_a_step_override()
    {
        await SeedAsync(("Kerdos", true, false));
        var (context, _, _) = TestFactories.UnitOfWork(DatabasePath);
        var checker = new DestinationUsageChecker(context);

        Assert.Equal(["Kerdos"], await checker.GetActiveAutomationNamesAsync(BoardId));        // destino padrão
        Assert.Equal(["Kerdos"], await checker.GetActiveAutomationNamesAsync(SecondBoard));    // destino da etapa
        Assert.Empty(await checker.GetActiveAutomationNamesAsync(Guid.NewGuid()));
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Column_is_in_use_when_it_is_an_entry_column()
    {
        await SeedAsync(("Kerdos", true, false), ("Rascunho", false, false));
        var (context, _, _) = TestFactories.UnitOfWork(DatabasePath);
        var checker = new ColumnUsageChecker(context);

        Assert.Equal(["Kerdos"], await checker.GetActiveAutomationNamesAsync(BoardId, ColumnId));
        Assert.Empty(await checker.GetActiveAutomationNamesAsync(BoardId, Guid.NewGuid()));
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Nothing_is_in_use_by_a_paused_or_archived_automation()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var paused = Create(Uses("Pausada"));
        Assert.False(paused.Activate(Ready()).IsError);
        paused.Pause(Now);
        var archived = Create(Uses("Arquivada"));
        archived.Archive(Now);
        await unitOfWork.AutomationRepository.AddAsync(paused);
        await unitOfWork.AutomationRepository.AddAsync(archived);
        await unitOfWork.CommitAsync();

        Assert.Empty(await new WorkspaceUsageChecker(context).GetActiveAutomationNamesAsync(RepoId));
        Assert.Empty(await new DestinationUsageChecker(context).GetActiveAutomationNamesAsync(BoardId));
        await context.DisposeAsync();
    }
}
