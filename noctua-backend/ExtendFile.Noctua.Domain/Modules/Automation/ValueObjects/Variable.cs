using System.Text.RegularExpressions;
using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;

namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>Variável da automação (RN-A03): nome <c>[a-z][a-z0-9_]*</c>, valor padrão e descrição.</summary>
public sealed partial record Variable(string Name, string? DefaultValue, string? Description)
{
    [GeneratedRegex(@"^[a-z][a-z0-9_]*\z")]
    private static partial Regex NamePattern();

    public static bool IsValidName(string? name) => name is not null && name.Length <= 40 && NamePattern().IsMatch(name);

    public static ErrorOr<Variable> Create(string name, string? defaultValue, string? description, string path)
    {
        var errors = new List<Error>();
        var trimmed = name?.Trim() ?? string.Empty;
        if (!IsValidName(trimmed))
            errors.Add(AutomationErrors.Invalid($"{path}.name", "O nome da variável deve começar com letra minúscula e ter só letras minúsculas, números e _."));
        else if (Defaults.ReservedPlaceholders.Contains(trimmed))
            errors.Add(AutomationErrors.Invalid($"{path}.name", $"\"{trimmed}\" é um nome reservado das instruções."));

        if (defaultValue is { Length: > Defaults.VariableValueMaxLength })
            errors.Add(AutomationErrors.Invalid($"{path}.defaultValue", $"O valor padrão deve ter no máximo {Defaults.VariableValueMaxLength} caracteres."));

        var trimmedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (trimmedDescription is { Length: > Defaults.VariableDescriptionMaxLength })
            errors.Add(AutomationErrors.Invalid($"{path}.description", $"A descrição deve ter no máximo {Defaults.VariableDescriptionMaxLength} caracteres."));

        return errors.Count > 0 ? errors : new Variable(trimmed, defaultValue, trimmedDescription);
    }
}
