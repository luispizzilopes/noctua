using ExtendFile.Noctua.Domain.Exceptions;
using ExtendFile.Noctua.Infrastructure.Extensions;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>UoW, eventos, concorrência e convenções sobre SQLite real em arquivo temporário.</summary>
public class PersistenceTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private string DatabasePath => _temp.Combine("noctua.db");

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task Commit_persists_and_increments_version()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var aggregate = TestFactories.Aggregate();
        context.TestAggregates.Add(aggregate);
        await unitOfWork.CommitAsync();
        Assert.Equal(1, aggregate.Version);

        aggregate.Rename("Pesquisa semanal");
        await unitOfWork.CommitAsync();
        Assert.Equal(2, aggregate.Version);

        await using var reader = TestDbContext.Create(DatabasePath);
        var loaded = await reader.TestAggregates.AsNoTracking().SingleAsync();
        Assert.Equal("Pesquisa semanal", loaded.Name);
        Assert.Equal(2, loaded.Version);
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Domain_events_are_published_only_after_commit()
    {
        var persistedWhenPublished = false;
        var (context, unitOfWork, publisher) = TestFactories.UnitOfWork(DatabasePath, async _ =>
        {
            await using var reader = TestDbContext.Create(DatabasePath);
            persistedWhenPublished = await reader.TestAggregates.AnyAsync();
        });

        context.TestAggregates.Add(TestAggregate.Create("Pesquisa", FakeClock.DefaultNow));
        await unitOfWork.CommitAsync();

        Assert.IsType<TestAggregateCreated>(Assert.Single(publisher.Published));
        Assert.True(persistedWhenPublished);
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Failed_commit_writes_nothing_and_publishes_nothing()
    {
        var (seedContext, seedUnitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        seedContext.TestAggregates.Add(TestFactories.Aggregate("Existente"));
        await seedUnitOfWork.CommitAsync();
        await seedContext.DisposeAsync();

        var (context, unitOfWork, publisher) = TestFactories.UnitOfWork(DatabasePath);
        context.TestAggregates.Add(TestAggregate.Create("Novo", FakeClock.DefaultNow));
        context.TestAggregates.Add(TestAggregate.Create("Existente", FakeClock.DefaultNow));

        await Assert.ThrowsAsync<DbUpdateException>(() => unitOfWork.CommitAsync());

        await using var reader = TestDbContext.Create(DatabasePath);
        Assert.Equal(["Existente"], await reader.TestAggregates.Select(x => x.Name).ToListAsync());
        Assert.Empty(publisher.Published);
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Concurrent_update_raises_conflict_and_clears_tracked_state()
    {
        var (seedContext, seedUnitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var aggregate = TestFactories.Aggregate();
        seedContext.TestAggregates.Add(aggregate);
        await seedUnitOfWork.CommitAsync();
        await seedContext.DisposeAsync();

        var (first, firstUnitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var (second, secondUnitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        var fromFirst = await first.TestAggregates.SingleAsync();
        var fromSecond = await second.TestAggregates.SingleAsync();

        fromFirst.Rename("Primeira");
        await firstUnitOfWork.CommitAsync();

        fromSecond.Rename("Segunda");
        await Assert.ThrowsAsync<ConcurrencyConflictException>(() => secondUnitOfWork.CommitAsync());
        Assert.Empty(second.ChangeTracker.Entries());

        var reloaded = await second.TestAggregates.SingleAsync();
        Assert.Equal("Primeira", reloaded.Name);
        await first.DisposeAsync();
        await second.DisposeAsync();
    }

    [Fact]
    public async Task Dates_round_trip_as_utc()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        context.TestAggregates.Add(TestFactories.Aggregate(createdAt: FakeClock.DefaultNow));
        await unitOfWork.CommitAsync();
        await context.DisposeAsync();

        await using var reader = TestDbContext.Create(DatabasePath);
        var loaded = await reader.TestAggregates.SingleAsync();
        Assert.Equal(DateTimeKind.Utc, loaded.CreatedAt.Kind);
        Assert.Equal(FakeClock.DefaultNow, loaded.CreatedAt);
    }

    [Fact]
    public async Task Pagination_beyond_last_page_returns_empty_items_and_total()
    {
        var (context, unitOfWork, _) = TestFactories.UnitOfWork(DatabasePath);
        for (var i = 0; i < 5; i++)
            context.TestAggregates.Add(TestFactories.Aggregate($"Automação {i}"));
        await unitOfWork.CommitAsync();

        var query = context.TestAggregates.AsNoTracking().OrderBy(x => x.Name);
        var lastPage = await query.ToPaginedResultAsync(new PaginationParams { Page = 3, PageSize = 2 });
        var beyond = await query.ToPaginedResultAsync(new PaginationParams { Page = 10, PageSize = 2 });

        Assert.Single(lastPage.Items);
        Assert.Equal(3, lastPage.TotalPages);
        Assert.Empty(beyond.Items);
        Assert.Equal(5, beyond.TotalCount);
        Assert.Equal(10, beyond.Page);
        await context.DisposeAsync();
    }
}
