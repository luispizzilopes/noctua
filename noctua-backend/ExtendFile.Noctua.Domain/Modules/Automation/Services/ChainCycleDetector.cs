using ExtendFile.Noctua.Domain.Modules.Automation.Contexts;

namespace ExtendFile.Noctua.Domain.Modules.Automation.Services;

/// <summary>
/// Barra ciclos entre automações encadeadas, direto ou indireto (RN-S11): se A dispara B e B dispara C, C não pode
/// disparar A. O grafo vem de todos os gatilhos encadeados das automações não arquivadas.
/// </summary>
public static class ChainCycleDetector
{
    /// <summary>
    /// Nomes do primeiro ciclo encontrado, com a primeira repetida no fim (ex.: A, B, C, A), ou nulo se não há ciclo.
    /// A aresta vai da origem para a automação encadeada: <c>Sources</c> de um nó disparam esse nó.
    /// </summary>
    /// <param name="startAt">Automação por onde começar a busca; o ciclo que passa por ela é citado a partir dela.</param>
    public static IReadOnlyList<string>? FindCycle(IReadOnlyDictionary<Guid, ChainNode> graph, Guid? startAt = null)
    {
        // origem -> automações que ela dispara
        var triggers = new Dictionary<Guid, List<Guid>>();
        foreach (var (id, node) in graph)
        {
            foreach (var source in node.Sources)
            {
                if (!triggers.TryGetValue(source, out var list))
                    triggers[source] = list = [];
                list.Add(id);
            }
        }

        var state = new Dictionary<Guid, int>();      // 1 = visitando, 2 = concluído
        var stack = new List<Guid>();

        IReadOnlyList<string>? Visit(Guid id)
        {
            state[id] = 1;
            stack.Add(id);

            foreach (var next in triggers.GetValueOrDefault(id) ?? [])
            {
                if (state.GetValueOrDefault(next) == 1)
                {
                    var start = stack.IndexOf(next);
                    return stack.Skip(start).Append(next).Select(NameOf).ToList();
                }

                if (state.GetValueOrDefault(next) == 0 && Visit(next) is { } cycle)
                    return cycle;
            }

            stack.RemoveAt(stack.Count - 1);
            state[id] = 2;
            return null;
        }

        string NameOf(Guid id) => graph.TryGetValue(id, out var node) ? node.Name : id.ToString();

        var order = (startAt is { } first ? new[] { first } : [])
            .Concat(graph.Keys).Concat(triggers.Keys).Distinct().ToList();

        foreach (var id in order)
        {
            if (state.GetValueOrDefault(id) == 0 && Visit(id) is { } cycle)
                return cycle;
        }

        return null;
    }
}
