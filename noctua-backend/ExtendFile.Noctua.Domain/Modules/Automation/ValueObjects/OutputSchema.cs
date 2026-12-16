using ErrorOr;
using ExtendFile.Noctua.Domain.Modules.Automation.Constants;
using ExtendFile.Noctua.Domain.Modules.Automation.Enums;

namespace ExtendFile.Noctua.Domain.Modules.Automation.ValueObjects;

/// <summary>Formato de retorno de uma etapa: os campos que o Claude deve devolver, além do retorno padrão (RN-S12).</summary>
public sealed class OutputSchema
{
    public IReadOnlyList<ReturnField> Fields { get; }

    private OutputSchema(IReadOnlyList<ReturnField> fields) => Fields = fields;

    public static OutputSchema Empty { get; } = new([]);

    public ReturnField? Find(string name) => Fields.FirstOrDefault(f => f.Name == name);

    public static ErrorOr<OutputSchema> Create(IEnumerable<ReturnField>? fields, string path)
    {
        var list = (fields ?? []).ToList();
        var errors = new List<Error>();

        if (list.Count > Defaults.MaxReturnFields)
            errors.Add(AutomationErrors.Invalid(path, $"Use no máximo {Defaults.MaxReturnFields} campos de retorno."));

        var clean = new List<ReturnField>();
        for (var i = 0; i < list.Count && i < Defaults.MaxReturnFields; i++)
        {
            var field = list[i];
            var fieldPath = $"{path}[{i}]";
            var name = field.Name?.Trim() ?? string.Empty;

            if (!Variable.IsValidName(name))
                errors.Add(AutomationErrors.Invalid($"{fieldPath}.name", "O nome do campo deve começar com letra minúscula e ter só letras minúsculas, números e _."));
            else if (Defaults.StandardReturnFields.Contains(name))
                errors.Add(AutomationErrors.Invalid($"{fieldPath}.name", $"\"{name}\" já faz parte do retorno padrão."));
            else if (clean.Any(f => f.Name == name))
                errors.Add(AutomationErrors.Invalid($"{fieldPath}.name", $"O campo \"{name}\" está repetido."));

            if (!Enum.IsDefined(field.Type))
                errors.Add(AutomationErrors.Invalid($"{fieldPath}.type", "O tipo do campo é inválido."));

            if (field.Type == ReturnFieldType.Number)
            {
                if (field.Min is { } min && field.Max is { } max && min > max)
                    errors.Add(AutomationErrors.Invalid($"{fieldPath}.min", "O mínimo não pode ser maior que o máximo."));
            }
            else if (field.Min is not null || field.Max is not null)
            {
                errors.Add(AutomationErrors.Invalid($"{fieldPath}.min", "A faixa só vale para campos numéricos."));
            }

            clean.Add(field with { Name = name, Description = string.IsNullOrWhiteSpace(field.Description) ? null : field.Description.Trim() });
        }

        return errors.Count > 0 ? errors : new OutputSchema(clean);
    }
}
