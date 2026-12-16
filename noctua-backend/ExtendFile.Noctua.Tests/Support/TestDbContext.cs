using ExtendFile.Noctua.Infrastructure.Context;
using ExtendFile.Noctua.Infrastructure.Interceptor;
using Microsoft.EntityFrameworkCore;

namespace ExtendFile.Noctua.Tests.Support;

/// <summary>
/// AppDbContext com um agregado de teste, sobre SQLite real em arquivo temporário.
/// Herda as convenções de produção (UTC, versão otimista).
/// </summary>
public class TestDbContext : AppDbContext
{
    public DbSet<TestAggregate> TestAggregates => Set<TestAggregate>();

    public TestDbContext(DbContextOptions<TestDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TestAggregate>(entity =>
        {
            entity.ToTable("TestAggregates");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).IsRequired();
            entity.HasIndex(x => x.Name).IsUnique();
            entity.Ignore(x => x.DomainEvents);
        });

        base.OnModelCreating(modelBuilder);
    }

    public static TestDbContext Create(string databasePath, DomainEventsBuffer? buffer = null)
    {
        var builder = new DbContextOptionsBuilder<TestDbContext>()
            .UseSqlite(DatabaseInitializer.BuildConnectionString(databasePath));

        if (buffer is not null)
            builder.AddInterceptors(new DomainEventsPublishInterceptor(buffer));

        var context = new TestDbContext(builder.Options);
        context.Database.EnsureCreated();
        return context;
    }
}
