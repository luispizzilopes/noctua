using System.Reflection;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;

namespace ExtendFile.Noctua.Application.Modules.Automation.Services;

public sealed record AutomationTemplate(string Key, AutomationDocument Document);

/// <summary>
/// Modelos prontos (RN-A02), embutidos no assembly como JSON no mesmo formato do snapshot. Espaços de trabalho e
/// destino ficam de fora: são pendências a preencher antes de ativar.
/// </summary>
public static class AutomationTemplates
{
    private static readonly Lazy<IReadOnlyList<AutomationTemplate>> Loaded = new(Load);

    public static IReadOnlyList<AutomationTemplate> All => Loaded.Value;

    public static AutomationTemplate? Find(string? key)
        => All.FirstOrDefault(t => string.Equals(t.Key, key?.Trim(), StringComparison.OrdinalIgnoreCase));

    private static IReadOnlyList<AutomationTemplate> Load()
    {
        // A ordem é a da lista de modelos prontos do produto.
        var keys = new[] { Defaults.Templates.DailyResearchKey, Defaults.Templates.ResearchPlanPrKey, Defaults.Templates.UpdateSheetKey };
        var assembly = typeof(AutomationTemplates).Assembly;

        return keys.Select(key =>
        {
            var resource = assembly.GetManifestResourceNames().Single(n => n.EndsWith($".{key}.json", StringComparison.Ordinal));
            using var stream = assembly.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(stream);
            var document = AutomationSnapshots.DeserializeDocument(reader.ReadToEnd());
            return new AutomationTemplate(key, document.Value);
        }).ToList();
    }
}
