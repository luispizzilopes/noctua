using System.Text.Json;
using ExtendFile.Noctua.Domain.Modules.Automation.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Automation;

public static class JsonColumnExtensions
{
    /// <summary>
    /// Guarda o valor como JSON numa coluna de texto, comparando por valor (o JSON serializado) para o EF detectar
    /// alterações em listas e registros. Usa as mesmas opções dos snapshots das versões.
    /// </summary>
    public static PropertyBuilder<T> HasJsonConversion<T>(this PropertyBuilder<T> builder)
    {
        var options = AutomationJson.Options;
        builder.HasConversion(
            value => JsonSerializer.Serialize(value, options),
            json => JsonSerializer.Deserialize<T>(json, options)!,
            new ValueComparer<T>(
                (a, b) => JsonSerializer.Serialize(a, options) == JsonSerializer.Serialize(b, options),
                value => JsonSerializer.Serialize(value, options).GetHashCode(),
                value => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, options), options)!));
        return builder.HasColumnType("TEXT");
    }
}
