using ExtendFile.Noctua.BuildingBlocks.Common.Class.AggregateRoot;
using ExtendFile.Noctua.Infrastructure.Context.Conventions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace ExtendFile.Noctua.Infrastructure.Context;

public class AppDbContext : DbContext
{
    public const string VersionPropertyName = nameof(AggregateRoot<Guid>.Version);

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    /// <summary>Permite contextos derivados (ex.: testes de infraestrutura).</summary>
    protected AppDbContext(DbContextOptions options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
        ConfigureAggregateVersions(modelBuilder);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQLite não guarda o Kind; tudo no banco é UTC e volta marcado como UTC.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        IncrementAggregateVersions();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        IncrementAggregateVersions();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private static void ConfigureAggregateVersions(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!IsAggregateRoot(entityType.ClrType) || entityType.BaseType is not null)
                continue;

            modelBuilder.Entity(entityType.ClrType)
                .Property(VersionPropertyName)
                .IsConcurrencyToken();
        }
    }

    private void IncrementAggregateVersions()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified) || !IsAggregateRoot(entry.Entity.GetType()))
                continue;

            IncrementVersion(entry);
        }
    }

    private static void IncrementVersion(EntityEntry entry)
    {
        var version = entry.Property(VersionPropertyName);
        version.CurrentValue = (long)(version.OriginalValue ?? 0L) + 1;
    }

    private static bool IsAggregateRoot(Type type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(AggregateRoot<>))
                return true;
        }

        return false;
    }
}
