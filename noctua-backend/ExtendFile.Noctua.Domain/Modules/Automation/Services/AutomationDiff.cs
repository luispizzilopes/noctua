using System.Text.Json;
using System.Text.Json.Nodes;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

public enum DiffScope { Automation = 1, Step = 2, Link = 3, Trigger = 4 }

public enum DiffKind { Added = 1, Removed = 2, Changed = 3 }

public sealed record FieldChange(string Field, string? Before, string? After);

/// <param name="Subject">Nome da etapa, ligação ("origem → destino") ou tipo do gatilho; o nome da automação no escopo Automation.</param>
/// <param name="Fields">Campos que mudaram (só em <see cref="DiffKind.Changed"/>; Added/Removed trazem todos os campos).</param>
public sealed record DiffEntry(DiffScope Scope, DiffKind Kind, string Subject, Guid? Id, IReadOnlyList<FieldChange> Fields);

/// <summary>
/// Diferenças entre duas versões por campo (RN-A10): automação, etapas, ligações e gatilhos adicionados, removidos ou
/// alterados. Etapas e gatilhos são comparados pela identidade estável (<c>Id</c>), então renomear não vira "remover e
/// adicionar"; ligações pelo par de etapas.
/// </summary>
public static class AutomationDiff
{
    public static IReadOnlyList<DiffEntry> Compute(AutomationDocument older, AutomationDocument newer)
    {
        var entries = new List<DiffEntry>();

        var automationChanges = Compare(Bag(older with { Steps = null, Triggers = null }), Bag(newer with { Steps = null, Triggers = null }));
        if (automationChanges.Count > 0)
            entries.Add(new DiffEntry(DiffScope.Automation, DiffKind.Changed, newer.Name, null, automationChanges));

        var fromSteps = (older.Steps ?? []).ToDictionary(s => s.Id ?? Guid.Empty);
        var toSteps = (newer.Steps ?? []).ToDictionary(s => s.Id ?? Guid.Empty);
        var keyOf = (IReadOnlyList<StepDocument> steps) => steps.ToDictionary(s => s.Key, s => s.Name);

        foreach (var (id, step) in toSteps)
        {
            if (!fromSteps.TryGetValue(id, out var before))
            {
                entries.Add(new DiffEntry(DiffScope.Step, DiffKind.Added, step.Name, id, Fields(Bag(Strip(step)), added: true)));
                continue;
            }

            var changes = Compare(Bag(Strip(before)), Bag(Strip(step)));
            if (changes.Count > 0)
                entries.Add(new DiffEntry(DiffScope.Step, DiffKind.Changed, step.Name, id, changes));
        }

        foreach (var (id, step) in fromSteps.Where(kv => !toSteps.ContainsKey(kv.Key)))
            entries.Add(new DiffEntry(DiffScope.Step, DiffKind.Removed, step.Name, id, Fields(Bag(Strip(step)), added: false)));

        DiffLinks(older, newer, keyOf(older.Steps ?? []), keyOf(newer.Steps ?? []), entries);

        var fromTriggers = (older.Triggers ?? []).ToDictionary(t => t.Id ?? Guid.Empty);
        var toTriggers = (newer.Triggers ?? []).ToDictionary(t => t.Id ?? Guid.Empty);
        foreach (var (id, trigger) in toTriggers)
        {
            if (!fromTriggers.TryGetValue(id, out var before))
                entries.Add(new DiffEntry(DiffScope.Trigger, DiffKind.Added, trigger.Schedule.Type.ToString(), id, Fields(Bag(trigger), added: true)));
            else if (Compare(Bag(before), Bag(trigger)) is { Count: > 0 } changes)
                entries.Add(new DiffEntry(DiffScope.Trigger, DiffKind.Changed, trigger.Schedule.Type.ToString(), id, changes));
        }

        foreach (var (id, trigger) in fromTriggers.Where(kv => !toTriggers.ContainsKey(kv.Key)))
            entries.Add(new DiffEntry(DiffScope.Trigger, DiffKind.Removed, trigger.Schedule.Type.ToString(), id, Fields(Bag(trigger), added: false)));

        return entries;
    }

    private static void DiffLinks(
        AutomationDocument older, AutomationDocument newer, Dictionary<string, string> fromNames, Dictionary<string, string> toNames, List<DiffEntry> entries)
    {
        // Ligação = (etapa de origem pela identidade, chave da etapa de destino).
        static Dictionary<(Guid, string), (int Order, LinkDocument Link, string FromName)> Index(AutomationDocument d)
        {
            var map = new Dictionary<(Guid, string), (int, LinkDocument, string)>();
            foreach (var step in d.Steps ?? [])
            {
                var order = 0;
                foreach (var link in step.Links ?? [])
                    map[(step.Id ?? Guid.Empty, link.To)] = (order++, link, step.Name);
            }

            return map;
        }

        var before = Index(older);
        var after = Index(newer);

        string Subject((Guid, string) key, string fromName, Dictionary<string, string> names)
            => $"{fromName} → {names.GetValueOrDefault(key.Item2, key.Item2)}";

        foreach (var (key, value) in after)
        {
            var bag = LinkBag(value.Order, value.Link);
            if (!before.TryGetValue(key, out var old))
                entries.Add(new DiffEntry(DiffScope.Link, DiffKind.Added, Subject(key, value.FromName, toNames), key.Item1, Fields(bag, added: true)));
            else if (Compare(LinkBag(old.Order, old.Link), bag) is { Count: > 0 } changes)
                entries.Add(new DiffEntry(DiffScope.Link, DiffKind.Changed, Subject(key, value.FromName, toNames), key.Item1, changes));
        }

        foreach (var (key, value) in before.Where(kv => !after.ContainsKey(kv.Key)))
            entries.Add(new DiffEntry(DiffScope.Link, DiffKind.Removed, Subject(key, value.FromName, fromNames), key.Item1, Fields(LinkBag(value.Order, value.Link), added: false)));
    }

    private static StepDocument Strip(StepDocument step) => step with { Links = null, UnrestrictedConfirmation = null };

    private static SortedDictionary<string, string> LinkBag(int order, LinkDocument link)
    {
        var bag = Bag(link with { To = string.Empty });
        bag.Remove("to");
        bag["order"] = order.ToString();
        return bag;
    }

    private static SortedDictionary<string, string> Bag<T>(T value)
    {
        var bag = new SortedDictionary<string, string>(StringComparer.Ordinal);
        if (JsonSerializer.SerializeToNode(value, AutomationJson.Options) is JsonObject node)
        {
            foreach (var (name, child) in node)
                bag[name] = child?.ToJsonString() ?? "null";
        }

        return bag;
    }

    private static List<FieldChange> Compare(SortedDictionary<string, string> before, SortedDictionary<string, string> after)
        => before.Keys.Union(after.Keys).Order(StringComparer.Ordinal)
            .Where(field => before.GetValueOrDefault(field) != after.GetValueOrDefault(field))
            .Select(field => new FieldChange(field, before.GetValueOrDefault(field), after.GetValueOrDefault(field)))
            .ToList();

    private static List<FieldChange> Fields(SortedDictionary<string, string> bag, bool added)
        => bag.Select(kv => added ? new FieldChange(kv.Key, null, kv.Value) : new FieldChange(kv.Key, kv.Value, null)).ToList();
}
