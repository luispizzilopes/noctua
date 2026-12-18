using ExtendFile.Noctua.Domain.Modules.Automation.Documents;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Email.Services;

/// <summary>Os campos de retorno do tipo HTML de uma automação, como "etapa.campo": os únicos que entram sem escape no e-mail.</summary>
public static class EmailHtmlFields
{
    public static IReadOnlySet<string> From(AutomationDocument? definition)
        => (definition?.Steps ?? [])
            .SelectMany(step => (step.ReturnFields ?? []).Where(f => f.Type == ReturnFieldType.Html).Select(f => $"{step.Key}.{f.Name}"))
            .ToHashSet(StringComparer.Ordinal);
}
