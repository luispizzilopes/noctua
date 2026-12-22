using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Domain.Interfaces.Repositories.Automation;
using ExtendFile.Noctua.Domain.Modules.Organization.Aggregates;
using ExtendFile.Noctua.Domain.Modules.Organization.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using static ExtendFile.Noctua.Tests.Support.AutomationTestData;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Pastas e etiquetas no SQLite real, com as migrations aplicadas de verdade (RN-A17 a RN-A22).</summary>
public class FoldersAndTagsPersistenceTests : IDisposable
{
    private const string PreviousMigration = "20261222020138_AddRunResume";

    private readonly TempDirectory _temp = new();
    private string DatabasePath => _temp.Combine("noctua.db");

    public void Dispose() => _temp.Dispose();

    private AppDbContext Migrations()
        => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(DatabaseInitializer.BuildConnectionString(DatabasePath)).Options);

    private static Guid Id(int n) => Guid.Parse($"00000000-0000-0000-0000-{n:D12}");

    /// <summary>Automações reais com essas etiquetas (cada nome vira uma etiqueta cadastrada) e a lista de ids, na ordem.</summary>
    private async Task<IReadOnlyList<Guid>> SaveAutomationsAsync(params string[][] tagsPerAutomation)
    {
        var (db, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var registry = new Dictionary<string, Tag>();
        var ids = new List<Guid>();
        for (var i = 0; i < tagsPerAutomation.Length; i++)
        {
            foreach (var name in tagsPerAutomation[i])
                registry.TryAdd(TagName.Normalize(name), Tag.Create(TagName.Create(name).Value, Now));
            var automation = Create(Doc($"Automação {i + 1}") with { Tags = tagsPerAutomation[i] }, Rules() with { Tags = registry });
            await unitOfWork.AutomationRepository.AddAsync(automation);
            ids.Add(automation.Id);
        }

        await unitOfWork.CommitAsync();
        await db.DisposeAsync();
        return ids;
    }

    /// <summary>Volta ao esquema antigo (texto por automação), grafa as etiquetas como eram e aplica a migration de novo.</summary>
    private async Task MigrateLegacyAsync(IReadOnlyList<Guid> automationIds, params (int Automation, string Value)[] spellings)
    {
        await using var context = Migrations();
        var migrator = context.GetService<IMigrator>();
        await migrator.MigrateAsync(PreviousMigration);
        await context.Database.ExecuteSqlRawAsync("DELETE FROM \"AutomationTags\"");
        var n = 100;
        foreach (var (automation, value) in spellings)
        {
            await context.Database.ExecuteSqlRawAsync(
                "INSERT INTO \"AutomationTags\" (\"Id\", \"AutomationId\", \"Value\") VALUES ({0}, {1}, {2})",
                Id(n++).ToString().ToUpperInvariant(), automationIds[automation].ToString().ToUpperInvariant(), value);
        }

        await migrator.MigrateAsync();
    }

    // ---------- 3.1 migration

    [Fact]
    public async Task The_migration_turns_existing_tags_into_registered_ones_unifying_spellings()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();
        var ids = await SaveAutomationsAsync(["x"], ["x"], ["x"]);

        await MigrateLegacyAsync(ids,
            (0, "Kerdos"), (1, "kerdos"), (2, "kerdos"),
            (0, "IA"), (1, "ia"),
            (2, "finanças"));

        await using var verify = Migrations();
        var tags = await verify.Database.SqlQueryRaw<string>("SELECT Name || '|' || NormalizedName AS Value FROM Tags ORDER BY NormalizedName").ToListAsync();
        var links = await verify.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM AutomationTags").SingleAsync();
        var orphans = await verify.Database.SqlQueryRaw<int>(
            "SELECT COUNT(*) AS Value FROM AutomationTags a WHERE NOT EXISTS (SELECT 1 FROM Tags t WHERE t.Id = a.TagId)").SingleAsync();
        var perTag = await verify.Database.SqlQueryRaw<string>(
            "SELECT t.NormalizedName || '=' || COUNT(*) AS Value FROM AutomationTags a JOIN Tags t ON t.Id = a.TagId GROUP BY t.NormalizedName ORDER BY 1").ToListAsync();
        var tagIds = await verify.Database.SqlQueryRaw<string>("SELECT Id AS Value FROM Tags").ToListAsync();

        // A grafia mais usada vira o nome; empate, a mais antiga.
        Assert.Equal(["finanças|finanças", "IA|ia", "kerdos|kerdos"], tags);
        Assert.Equal(6, links);
        Assert.Equal(0, orphans);
        Assert.Equal(["finanças=1", "ia=2", "kerdos=3"], perTag);
        Assert.All(tagIds, id => Assert.Equal(Guid.Parse(id).ToString().ToUpperInvariant(), id));
    }

    [Fact]
    public async Task The_migrated_tags_are_loaded_with_their_automations_and_filter_by_normalized_name()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();

        var (db, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var tag = Tag.Create(TagName.Create("Kerdos").Value, Now);
        var automation = Create(Doc("Pesquisa") with { Tags = ["kerdos"] }, Rules() with { Tags = new Dictionary<string, Tag> { ["kerdos"] = tag } });
        await unitOfWork.AutomationRepository.AddAsync(automation);
        await unitOfWork.CommitAsync();
        await db.DisposeAsync();

        var (reader, readerUnitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var loaded = (await readerUnitOfWork.AutomationRepository.GetByIdAsync(automation.Id))!;
        var byTag = await readerUnitOfWork.AutomationRepository.ListAsync(new AutomationFilter(Tag: "  KERDOS "), new PaginationParams());

        Assert.Equal(["Kerdos"], loaded.ToDocument().Tags);
        Assert.Equal([automation.Id], byTag.Items.Select(a => a.Id));
        await reader.DisposeAsync();
    }

    [Fact]
    public async Task Rolling_the_migration_back_restores_the_text_of_each_tag()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();
        var ids = await SaveAutomationsAsync(["Kerdos", "ia"], ["kerdos"]);

        await using (var before = Migrations())
            Assert.Equal(3, await before.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM AutomationTags").SingleAsync());
        await using (var context = Migrations())
            await context.GetService<IMigrator>().MigrateAsync(PreviousMigration);

        await using var verify = Migrations();
        var values = await verify.Database.SqlQueryRaw<string>(
            "SELECT AutomationId || '=' || Value AS Value FROM AutomationTags ORDER BY Value").ToListAsync();

        var expected = new[]
        {
            $"{ids[0].ToString().ToUpperInvariant()}=ia", $"{ids[0].ToString().ToUpperInvariant()}=Kerdos", $"{ids[1].ToString().ToUpperInvariant()}=Kerdos"
        };
        Assert.Equal(expected.Order(StringComparer.Ordinal), values.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Startup_repairs_the_normalization_of_accented_names_and_merges_what_became_equal()
    {
        await using var context = Migrations();
        await context.Database.MigrateAsync();
        await context.Database.OpenConnectionAsync();
        await context.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = OFF");
        // O SQLite só minusculiza ASCII: "ÁGUA" e "água" chegam como etiquetas diferentes e "Chuva" com a forma errada.
        foreach (var (id, name, normalized) in new[] { (1, "ÁGUA", "ÁGUA"), (2, "água", "água"), (3, "Ônibus", "Ônibus") })
        {
            await context.Database.ExecuteSqlRawAsync(
                "INSERT INTO \"Tags\" (\"Id\", \"Name\", \"NormalizedName\", \"CreatedAtUtc\", \"Version\") VALUES ({0}, {1}, {2}, '2026-12-01 00:00:00', 0)",
                Id(id).ToString().ToUpperInvariant(), name, normalized);
        }

        foreach (var (link, automation, tag) in new[] { (10, 1, 1), (11, 1, 2), (12, 2, 2) })
        {
            await context.Database.ExecuteSqlRawAsync(
                "INSERT INTO \"AutomationTags\" (\"Id\", \"AutomationId\", \"TagId\") VALUES ({0}, {1}, {2})",
                Id(link).ToString().ToUpperInvariant(), Id(automation).ToString().ToUpperInvariant(), Id(tag).ToString().ToUpperInvariant());
        }

        await context.Database.CloseConnectionAsync();

        await DatabaseInitializer.InitializeAsync(context);

        var tags = await context.Database.SqlQueryRaw<string>("SELECT Name || '|' || NormalizedName AS Value FROM Tags ORDER BY Name").ToListAsync();
        var links = await context.Database.SqlQueryRaw<string>(
            "SELECT AutomationId || '>' || TagId AS Value FROM AutomationTags ORDER BY 1").ToListAsync();
        Assert.Equal(["ÁGUA|água", "Ônibus|ônibus"], tags);
        // As duas ligações da automação 1 viraram uma só, e a da automação 2 foi para a mesma etiqueta.
        Assert.Equal(2, links.Count);
        Assert.Single(links.Select(l => l.Split('>')[1]).Distinct());
    }

    // ---------- 3.3 índices

    [Theory]
    [InlineData("SELECT Id FROM Tags WHERE NormalizedName = 'kerdos'", "IX_Tags_NormalizedName")]
    [InlineData("SELECT Id FROM Folders WHERE Path = 'Projetos/Kerdos'", "IX_Folders_Path")]
    [InlineData("SELECT Id FROM Folders WHERE Path >= 'Projetos/' AND Path < 'Projetos0'", "IX_Folders_Path")]
    [InlineData("SELECT Id FROM Automations WHERE FolderId IN ('a', 'b') AND DeletedAtUtc IS NULL", "IX_Automations_FolderId")]
    [InlineData("SELECT AutomationId FROM AutomationTags WHERE TagId = 'a'", "IX_AutomationTags_TagId")]
    public async Task The_filters_use_an_index(string sql, string index)
    {
        await using var context = Migrations();
        await context.Database.MigrateAsync();

        var plan = new List<string>();
        await context.Database.OpenConnectionAsync();
        await using (var command = context.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = "EXPLAIN QUERY PLAN " + sql;   // o SQL vem das linhas de InlineData, nunca de entrada externa
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
                plan.Add(reader.GetString(3));
        }

        Assert.Contains(plan, line => line.Contains(index));
    }

    // ---------- repositórios

    [Fact]
    public async Task Descendants_are_found_by_path_without_mixing_siblings_with_a_similar_name_or_special_characters()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();

        var (db, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        Folder Make(string name, Folder? parent = null)
        {
            var created = Folder.Create(name, parent, [], Now).Value;
            unitOfWork.FolderRepository.AddAsync(created).GetAwaiter().GetResult();
            return created;
        }

        var kerdos = Make("Kerdos_%");
        var kerdosApp = Make("App", kerdos);
        var plan = Make("Plano", kerdosApp);
        var lookalike = Make("Kerdos_%2");
        var other = Make("Kerdos", lookalike);
        await unitOfWork.CommitAsync();
        await db.DisposeAsync();

        var (reader, readerUnitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var found = await readerUnitOfWork.FolderRepository.GetByIdAsync(kerdos.Id);
        var descendants = await readerUnitOfWork.FolderRepository.ListDescendantsAsync(found!);
        var ids = await readerUnitOfWork.FolderRepository.ResolveIdsAsync(kerdos.Id, includeSubfolders: true);
        var onlyThis = await readerUnitOfWork.FolderRepository.ResolveIdsAsync(kerdos.Id, includeSubfolders: false);
        var byPath = await readerUnitOfWork.FolderRepository.GetByPathAsync("kerdos_%/app/PLANO");

        Assert.Equal(["Kerdos_%/App", "Kerdos_%/App/Plano"], descendants.Select(d => d.Path).ToArray());
        Assert.Equal(new[] { kerdos.Id, kerdosApp.Id, plan.Id }.Order(), ids.Order());
        Assert.Equal([kerdos.Id], onlyThis);
        Assert.Equal(plan.Id, byPath!.Id);
        Assert.DoesNotContain(other.Id, ids);
        await reader.DisposeAsync();
    }

    [Fact]
    public async Task Filtering_automations_by_folder_includes_subfolders_unless_told_otherwise_and_the_root_is_separate()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();

        var (db, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var projects = Folder.Create("Projetos", null, [], Now).Value;
        var kerdos = Folder.Create("Kerdos", projects, [], Now).Value;
        await unitOfWork.FolderRepository.AddAsync(projects);
        await unitOfWork.FolderRepository.AddAsync(kerdos);

        var inProjects = Create(Doc("Na pasta Projetos"));
        var inKerdos = Create(Doc("Na pasta Kerdos"));
        var inRoot = Create(Doc("Sem pasta"));
        inProjects.MoveToFolder(projects.Id, Now);
        inKerdos.MoveToFolder(kerdos.Id, Now);
        foreach (var automation in new[] { inProjects, inKerdos, inRoot })
            await unitOfWork.AutomationRepository.AddAsync(automation);
        await unitOfWork.CommitAsync();

        async Task<string[]> Names(AutomationFilter filter)
            => (await unitOfWork.AutomationRepository.ListAsync(filter, new PaginationParams())).Items.Select(a => a.Name).ToArray();

        Assert.Equal(["Na pasta Kerdos", "Na pasta Projetos"], await Names(new(FolderId: projects.Id)));
        Assert.Equal(["Na pasta Projetos"], await Names(new(FolderId: projects.Id, IncludeSubfolders: false)));
        Assert.Equal(["Na pasta Kerdos"], await Names(new(FolderId: kerdos.Id)));
        Assert.Equal(["Sem pasta"], await Names(new(Unfiled: true)));
        Assert.Empty(await Names(new(FolderId: Guid.NewGuid())));

        var counts = await unitOfWork.AutomationRepository.CountByFolderAsync();
        Assert.Equal((1, 1, 1), (counts.ByFolder[projects.Id], counts.ByFolder[kerdos.Id], counts.Unfiled));
        await db.DisposeAsync();
    }

    [Fact]
    public async Task Deleting_a_folder_never_deletes_the_automations_the_reference_is_just_cleared()
    {
        await using (var context = Migrations())
            await context.Database.MigrateAsync();

        var (db, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var folder = Folder.Create("Kerdos", null, [], Now).Value;
        await unitOfWork.FolderRepository.AddAsync(folder);
        var automation = Create(Doc("Pesquisa"));
        automation.MoveToFolder(folder.Id, Now);
        await unitOfWork.AutomationRepository.AddAsync(automation);
        await unitOfWork.CommitAsync();

        unitOfWork.FolderRepository.Remove(folder);
        await unitOfWork.CommitAsync();
        await db.DisposeAsync();

        var (reader, readerUnitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var loaded = await readerUnitOfWork.AutomationRepository.GetByIdAsync(automation.Id);
        Assert.NotNull(loaded);
        Assert.Null(loaded.FolderId);
        await reader.DisposeAsync();
    }
}
