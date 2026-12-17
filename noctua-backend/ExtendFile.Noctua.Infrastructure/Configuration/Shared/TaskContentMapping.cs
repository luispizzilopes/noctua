using System.Text.Json;
using System.Text.Json.Serialization;
using ExtendFile.Noctua.Domain.Modules.Shared.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExtendFile.Noctua.Infrastructure.Configuration.Shared;

/// <summary>
/// Mapeia o <see cref="TaskContent"/> como colunas da própria tabela (cartão ou item). Etiquetas e artefatos
/// ficam em JSON numa coluna de texto, comparados por valor para o EF detectar alterações.
/// </summary>
public static class TaskContentMapping
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    public static EntityTypeBuilder<TEntity> ConfigureTaskContent<TEntity>(
        this EntityTypeBuilder<TEntity> builder, System.Linq.Expressions.Expression<Func<TEntity, TaskContent?>> property)
        where TEntity : class
        => builder.ComplexProperty(property, content =>
        {
            content.Property(c => c.Title).IsRequired().HasMaxLength(TaskContent.TitleMaxLength);
            content.Property(c => c.Summary).HasMaxLength(TaskContent.SummaryMaxLength);
            content.Property(c => c.RunState).HasConversion<string>().HasMaxLength(30);

            content.Property(c => c.Labels)
                .HasConversion(
                    labels => JsonSerializer.Serialize(labels, Json),
                    json => (IReadOnlyList<string>)JsonSerializer.Deserialize<List<string>>(json, Json)!,
                    new ValueComparer<IReadOnlyList<string>>(
                        (a, b) => a!.SequenceEqual(b!),
                        v => v.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)),
                        v => v.ToList()))
                .HasColumnType("TEXT");

            content.Property(c => c.Artifacts)
                .HasConversion(
                    artifacts => JsonSerializer.Serialize(artifacts, Json),
                    json => (IReadOnlyList<TaskArtifact>)JsonSerializer.Deserialize<List<TaskArtifact>>(json, Json)!,
                    new ValueComparer<IReadOnlyList<TaskArtifact>>(
                        (a, b) => a!.SequenceEqual(b!),
                        v => v.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)),
                        v => v.ToList()))
                .HasColumnType("TEXT");

            content.Property(c => c.Recurrences)
                .HasConversion(
                    recurrences => JsonSerializer.Serialize(recurrences, Json),
                    json => (IReadOnlyList<TaskRecurrence>)JsonSerializer.Deserialize<List<TaskRecurrence>>(json, Json)!,
                    new ValueComparer<IReadOnlyList<TaskRecurrence>>(
                        (a, b) => a!.SequenceEqual(b!),
                        v => v.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)),
                        v => v.ToList()))
                .HasColumnType("TEXT")
                .HasDefaultValue(new List<TaskRecurrence>());
        });
}
