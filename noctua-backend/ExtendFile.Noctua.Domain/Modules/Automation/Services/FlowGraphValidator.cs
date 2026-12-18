using System.Globalization;
using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;
using ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

public sealed record GraphLink(string To, Condition? Condition);

public sealed record GraphStep(
    string Key, string Name, IReadOnlyList<ReturnField> Fields, RepeatSettings? Repeat, IReadOnlyList<GraphLink> Links);

/// <summary>
/// Regras de grafo da cascata (RN-S14 a RN-S19): uma só etapa inicial, tudo alcançável a partir dela, sem laços
/// (ramos podem se juntar), saídas com no máximo um "caso contrário" e ele por último, condições sobre campos que
/// a etapa de origem define e blocos de repetição bem aninhados. Devolve todos os problemas, com o caminho do campo.
/// </summary>
public static class FlowGraphValidator
{
    public static List<Error> Validate(IReadOnlyList<GraphStep> steps)
    {
        var errors = new List<Error>();
        var indexByKey = new Dictionary<string, int>();
        for (var i = 0; i < steps.Count; i++)
            indexByKey.TryAdd(steps[i].Key, i);

        var edges = new List<int>[steps.Count];
        for (var i = 0; i < steps.Count; i++)
            edges[i] = [];

        for (var i = 0; i < steps.Count; i++)
            CheckLinks(steps, i, indexByKey, edges[i], errors);

        if (steps.Count == 0)
            return errors;

        var inDegree = new int[steps.Count];
        foreach (var targets in edges)
        {
            foreach (var target in targets.Distinct())
                inDegree[target]++;
        }

        var initial = Enumerable.Range(0, steps.Count).Where(i => inDegree[i] == 0).ToList();
        if (initial.Count > 1)
            errors.Add(AutomationErrors.Invalid("steps", $"O fluxo precisa de uma só etapa inicial, mas há {initial.Count}: {Names(steps, initial)}."));

        var cycle = FindCycle(edges);
        if (cycle is not null)
        {
            var names = string.Join(" → ", cycle.Select(i => steps[i].Name));
            errors.Add(AutomationErrors.Invalid($"steps[{cycle[0]}].links", $"As ligações formam um laço: {names}."));
        }

        if (initial.Count == 1 && cycle is null)
        {
            var reached = Reach(edges, initial[0]);
            for (var i = 0; i < steps.Count; i++)
            {
                if (!reached.Contains(i))
                    errors.Add(AutomationErrors.Invalid($"steps[{i}]", $"A etapa \"{steps[i].Name}\" não é alcançável a partir da etapa inicial."));
            }
        }
        else if (initial.Count == 0 && cycle is null)
        {
            errors.Add(AutomationErrors.Invalid("steps", "O fluxo não tem etapa inicial."));
        }

        if (cycle is null)
            CheckRepeatBlocks(steps, indexByKey, edges, errors);

        return errors;
    }

    private static void CheckLinks(IReadOnlyList<GraphStep> steps, int index, Dictionary<string, int> indexByKey, List<int> edges, List<Error> errors)
    {
        var step = steps[index];
        var otherwise = new List<int>();

        for (var j = 0; j < step.Links.Count; j++)
        {
            var link = step.Links[j];
            var path = $"steps[{index}].links[{j}]";

            if (!indexByKey.TryGetValue(link.To ?? string.Empty, out var target))
                errors.Add(AutomationErrors.Invalid($"{path}.to", $"A etapa \"{link.To}\" não existe."));
            else
                edges.Add(target);

            if (link.Condition is not { } condition)
                continue;

            if (condition.Kind == ConditionKind.Otherwise)
                otherwise.Add(j);
            else if (condition.Kind == ConditionKind.Field)
                CheckFieldCondition(step, condition, $"{path}.condition", errors);
        }

        if (otherwise.Count > 1)
            errors.Add(AutomationErrors.Invalid($"steps[{index}].links[{otherwise[1]}].condition", "Cada etapa pode ter só uma saída \"caso contrário\"."));
        else if (otherwise.Count == 1 && otherwise[0] != step.Links.Count - 1)
            errors.Add(AutomationErrors.Invalid($"steps[{index}].links[{otherwise[0]}].condition", "A saída \"caso contrário\" deve ser a última da lista."));
    }

    private static void CheckFieldCondition(GraphStep step, Condition condition, string path, List<Error> errors)
    {
        var field = step.Fields.FirstOrDefault(f => f.Name == condition.Field);
        if (field is null)
        {
            errors.Add(AutomationErrors.Invalid(path, $"A etapa \"{step.Name}\" não define o campo \"{condition.Field}\" de retorno."));
            return;
        }

        var op = condition.Operator;
        var value = condition.Value ?? string.Empty;
        switch (field.Type)
        {
            case ReturnFieldType.Number:
                if (op is ConditionOperator.Contains)
                    errors.Add(AutomationErrors.Invalid(path, "Campos numéricos não aceitam \"contém\"."));
                else if (!double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                    errors.Add(AutomationErrors.Invalid(path, $"O campo \"{field.Name}\" é numérico: o valor \"{value}\" não é um número."));
                break;

            case ReturnFieldType.Boolean:
                if (op is not (ConditionOperator.Equals or ConditionOperator.NotEquals))
                    errors.Add(AutomationErrors.Invalid(path, "Campos verdadeiro/falso aceitam só \"igual\" e \"diferente\"."));
                else if (!bool.TryParse(value, out _))
                    errors.Add(AutomationErrors.Invalid(path, $"O campo \"{field.Name}\" é verdadeiro/falso: use true ou false."));
                break;

            case ReturnFieldType.Text:
                if (op is not (ConditionOperator.Equals or ConditionOperator.NotEquals or ConditionOperator.Contains))
                    errors.Add(AutomationErrors.Invalid(path, "Campos de texto aceitam \"igual\", \"diferente\" e \"contém\"."));
                break;

            case ReturnFieldType.Html:
                errors.Add(AutomationErrors.Invalid(path, $"O campo \"{field.Name}\" é um documento HTML e não pode ser usado em condição."));
                break;

            case ReturnFieldType.TextList:
                if (op is not ConditionOperator.Contains)
                    errors.Add(AutomationErrors.Invalid(path, "Listas de textos aceitam só \"contém\"."));
                break;

            default:
                errors.Add(AutomationErrors.Invalid(path, $"O campo \"{field.Name}\" é uma lista de objetos e não pode ser usado em condição."));
                break;
        }
    }

    /// <summary>Primeiro ciclo encontrado (índices, com o primeiro repetido no fim) ou nulo.</summary>
    private static List<int>? FindCycle(List<int>[] edges)
    {
        var color = new int[edges.Length];     // 0 branco, 1 cinza, 2 preto
        var stack = new List<int>();

        List<int>? Visit(int node)
        {
            color[node] = 1;
            stack.Add(node);
            foreach (var next in edges[node])
            {
                if (color[next] == 1)
                    return stack.Skip(stack.IndexOf(next)).Append(next).ToList();
                if (color[next] == 0 && Visit(next) is { } cycle)
                    return cycle;
            }

            stack.RemoveAt(stack.Count - 1);
            color[node] = 2;
            return null;
        }

        for (var i = 0; i < edges.Length; i++)
        {
            if (color[i] == 0 && Visit(i) is { } cycle)
                return cycle;
        }

        return null;
    }

    private static HashSet<int> Reach(List<int>[] edges, int from)
    {
        var seen = new HashSet<int> { from };
        var queue = new Queue<int>([from]);
        while (queue.Count > 0)
        {
            foreach (var next in edges[queue.Dequeue()])
            {
                if (seen.Add(next))
                    queue.Enqueue(next);
            }
        }

        return seen;
    }

    private static void CheckRepeatBlocks(IReadOnlyList<GraphStep> steps, Dictionary<string, int> indexByKey, List<int>[] edges, List<Error> errors)
    {
        var reach = Enumerable.Range(0, steps.Count).Select(i => Reach(edges, i)).ToArray();
        var blocks = new List<(int Start, HashSet<int> Nodes)>();

        for (var i = 0; i < steps.Count; i++)
        {
            if (steps[i].Repeat is not { } repeat)
                continue;

            var path = $"steps[{i}].repeat";

            if (!indexByKey.TryGetValue(repeat.SourceStepKey ?? string.Empty, out var source) || source == i || !reach[source].Contains(i))
            {
                errors.Add(AutomationErrors.Invalid($"{path}.sourceStepKey", "A lista de repetição deve vir de uma etapa anterior do fluxo."));
            }
            else
            {
                var field = steps[source].Fields.FirstOrDefault(f => f.Name == repeat.Field);
                if (field is null)
                    errors.Add(AutomationErrors.Invalid($"{path}.field", $"A etapa \"{steps[source].Name}\" não define o campo \"{repeat.Field}\"."));
                else if (field.Type is not (ReturnFieldType.TextList or ReturnFieldType.ObjectList))
                    errors.Add(AutomationErrors.Invalid($"{path}.field", $"O campo \"{field.Name}\" não é uma lista, então não pode ser repetido por item."));
            }

            if (repeat.MaxItems is { } max && max is < 1 or > 100)
                errors.Add(AutomationErrors.Invalid($"{path}.maxItems", "O máximo de itens deve estar entre 1 e 100."));

            if (string.IsNullOrWhiteSpace(repeat.EndStepKey))
            {
                blocks.Add((i, [i]));
                continue;
            }

            if (!indexByKey.TryGetValue(repeat.EndStepKey, out var end) || !reach[i].Contains(end))
            {
                errors.Add(AutomationErrors.Invalid($"{path}.endStepKey", "O fim do bloco deve ser uma etapa alcançável a partir do início da repetição."));
                continue;
            }

            // Etapas por onde passa algum caminho do início ao fim do bloco.
            var nodes = Enumerable.Range(0, steps.Count).Where(n => reach[i].Contains(n) && reach[n].Contains(end)).ToHashSet();
            var blockOk = true;

            foreach (var node in nodes.Where(n => n != end))
            {
                if (edges[node].Any(target => !nodes.Contains(target)))
                {
                    errors.Add(AutomationErrors.Invalid($"{path}.endStepKey", $"A etapa \"{steps[node].Name}\" sai do bloco de repetição antes do fim."));
                    blockOk = false;
                }
            }

            for (var outside = 0; outside < steps.Count; outside++)
            {
                if (nodes.Contains(outside) || !edges[outside].Any(target => target != i && nodes.Contains(target)))
                    continue;

                errors.Add(AutomationErrors.Invalid($"{path}.endStepKey", $"A etapa \"{steps[outside].Name}\" entra no meio do bloco de repetição."));
                blockOk = false;
            }

            if (blockOk)
                blocks.Add((i, nodes));
        }

        for (var a = 0; a < blocks.Count; a++)
        {
            for (var b = a + 1; b < blocks.Count; b++)
            {
                var overlap = blocks[a].Nodes.Intersect(blocks[b].Nodes).Any();
                var nested = blocks[a].Nodes.IsSubsetOf(blocks[b].Nodes) || blocks[b].Nodes.IsSubsetOf(blocks[a].Nodes);
                if (overlap && !nested)
                    errors.Add(AutomationErrors.Invalid($"steps[{blocks[b].Start}].repeat", "Os blocos de repetição devem estar um dentro do outro ou separados."));
            }
        }
    }

    private static string Names(IReadOnlyList<GraphStep> steps, IEnumerable<int> indexes)
        => string.Join(", ", indexes.Select(i => steps[i].Name));
}
