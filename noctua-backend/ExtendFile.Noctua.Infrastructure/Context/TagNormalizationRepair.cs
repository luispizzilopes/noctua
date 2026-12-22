using ExtendFile.Noctua.Domain.Modules.Organization.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace ExtendFile.Noctua.Infrastructure.Context;

/// <summary>
/// A migration <c>AddFoldersAndTags</c> normaliza as etiquetas antigas em SQL, que só minusculiza ASCII. Aqui o nome
/// normalizado passa a ser o do domínio (<see cref="TagName"/>); se dois nomes viram o mesmo, as ligações vão para a
/// primeira etiqueta e a outra sai (RN-A19).
/// </summary>
internal static class TagNormalizationRepair
{
    public static async Task RunAsync(AppDbContext context, CancellationToken cancellationToken)
    {
        var tags = await context.Database
            .SqlQueryRaw<TagRow>("SELECT \"Id\", \"Name\", \"NormalizedName\" FROM \"Tags\" ORDER BY \"CreatedAtUtc\", \"Name\"")
            .ToListAsync(cancellationToken);

        // Primeiro junta as que viraram iguais (assim nenhuma atualização esbarra no índice único), depois acerta os nomes.
        var kept = new Dictionary<string, TagRow>();
        foreach (var tag in tags)
        {
            var normalized = TagName.Normalize(tag.Name);
            if (kept.TryAdd(normalized, tag))
                continue;

            var target = kept[normalized];
            await context.Database.ExecuteSqlRawAsync(
                "UPDATE OR IGNORE \"AutomationTags\" SET \"TagId\" = {0} WHERE \"TagId\" = {1}", [target.Id, tag.Id], cancellationToken);
            await context.Database.ExecuteSqlRawAsync("DELETE FROM \"Tags\" WHERE \"Id\" = {0}", [tag.Id], cancellationToken);
        }

        foreach (var (normalized, tag) in kept.Where(kv => !string.Equals(kv.Value.NormalizedName, kv.Key, StringComparison.Ordinal)))
        {
            await context.Database.ExecuteSqlRawAsync(
                "UPDATE \"Tags\" SET \"NormalizedName\" = {0} WHERE \"Id\" = {1}", [normalized, tag.Id], cancellationToken);
        }
    }

    private sealed record TagRow(Guid Id, string Name, string NormalizedName);
}
