using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;
using ExtendFile.Noctua.Domain.Modules.Workspace.Enums;
using AutomationAggregate = ExtendFile.Noctua.Domain.Modules.Automation.Aggregates.Automation;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>Documentos e contextos de automação para os testes de domínio.</summary>
public static class AutomationTestData
{
    public static readonly DateTime Now = FakeClock.DefaultNow;
    public static readonly Guid BoardId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static readonly Guid ColumnId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    public static readonly Guid RepoId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    public static readonly Guid FolderId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    public static readonly Guid ProfileId = Guid.Parse("55555555-5555-5555-5555-555555555555");

    public static AuthoringRules Rules(
        IReadOnlyDictionary<Guid, ChainNode>? chain = null, int minInterval = 5, DateTime? now = null)
        => new(now ?? Now, minInterval,
            new Dictionary<Guid, WorkspaceInfo>
            {
                [RepoId] = new("Kerdos", "/work/kerdos", WorkspaceKind.Repository, true),
                [FolderId] = new("Planilhas", "/work/planilhas", WorkspaceKind.Folder, true)
            },
            new Dictionary<Guid, DestinationInfo>
            {
                [BoardId] = new(DestinationKind.Board, "Kerdos", new HashSet<Guid> { ColumnId })
            },
            chain ?? new Dictionary<Guid, ChainNode>());

    public static ActivationContext Activation(
        AuthoringRules? rules = null, bool claudeReady = true, IEnumerable<string>? secrets = null, IEnumerable<string>? failedModels = null)
        => new(rules ?? Rules(), claudeReady, claudeReady ? null : "Claude Code não instalado.",
            new HashSet<string>(secrets ?? []),
            new Dictionary<Guid, ModelProfileInfo> { [ProfileId] = new("Profundo", "opus") },
            new HashSet<string>(failedModels ?? []));

    public static StepDocument Step(
        string key, string? name = null, string instruction = "Faça algo.", ActionType type = ActionType.Free,
        IReadOnlyList<LinkDocument>? links = null, IReadOnlyList<ReturnField>? fields = null, Guid? id = null,
        Guid? workspaceId = null, RepeatSettings? repeat = null)
        => new(key, name ?? key.ToUpperInvariant(), instruction, type, id, WorkspaceId: workspaceId,
            ReturnFields: fields, Repeat: repeat, Links: links);

    public static LinkDocument Link(string to, Condition? condition = null) => new(to, condition);

    public static TriggerDocument Manual() => new(new Schedule(TriggerType.Manual));

    public static TriggerDocument Every(int minutes) => new(new Schedule(TriggerType.Interval, EveryMinutes: minutes));

    /// <summary>Automação completa e ativável: uma etapa, um gatilho manual e o quadro de destino.</summary>
    public static AutomationDocument Doc(
        string name = "Novas features", IReadOnlyList<StepDocument>? steps = null, IReadOnlyList<TriggerDocument>? triggers = null,
        IReadOnlyList<VariableDocument>? variables = null, SettingsDocument? settings = null, bool destination = true)
        => new(name, Steps: steps ?? [Step("pesquisa")], Triggers: triggers ?? [Manual()], Variables: variables,
            Settings: settings, Destination: destination ? new DestinationRef(DestinationKind.Board, BoardId) : null);

    public static AutomationAggregate Create(AutomationDocument? document = null, AuthoringRules? rules = null)
    {
        var result = AutomationAggregate.Create(document ?? Doc(), rules ?? Rules());
        Assert.False(result.IsError, string.Join("; ", result.IsError ? result.Errors.Select(e => $"{e.Code}: {e.Description}") : []));
        return result.Value;
    }

    public static AutomationAggregate CreateActive(AutomationDocument? document = null)
    {
        var automation = Create(document);
        var activated = automation.Activate(Activation());
        Assert.False(activated.IsError, string.Join("; ", activated.IsError ? activated.Errors.Select(e => $"{e.Code}: {e.Description}") : []));
        return automation;
    }
}
