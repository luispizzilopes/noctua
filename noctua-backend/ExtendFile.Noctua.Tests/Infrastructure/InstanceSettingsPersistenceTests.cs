using ExtendFile.Noctua.Application.Modules.Settings.EventHandlers;
using ExtendFile.Noctua.Domain.Modules.Settings.Enums;
using ExtendFile.Noctua.Domain.Modules.Settings.Events;
using ExtendFile.Noctua.Domain.Modules.Settings.ValueObjects;
using ExtendFile.Noctua.Infrastructure.Interceptor;
using ExtendFile.Noctua.Infrastructure.Services.Settings;
using ExtendFile.Noctua.Infrastructure.UnitOfWork;
using ExtendFile.Noctua.Tests.Support;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace ExtendFile.Noctua.Tests.Infrastructure;

/// <summary>Repositório de configurações e cache sobre SQLite real em arquivo temporário.</summary>
public class InstanceSettingsPersistenceTests : IDisposable
{
    private readonly TempDirectory _temp = new();
    private readonly InstanceSettingsCache _cache = new(new MemoryCache(new MemoryCacheOptions()));
    private string DatabasePath => _temp.Combine("noctua.db");

    public void Dispose() => _temp.Dispose();

    private (TestDbContext Context, UnitOfWork UnitOfWork) NewUnitOfWork()
    {
        var buffer = new DomainEventsBuffer();
        var context = TestDbContext.Create(DatabasePath, buffer);
        return (context, new UnitOfWork(context, buffer, new RecordingPublisher(), _cache));
    }

    [Fact]
    public async Task Author_name_round_trips_and_the_snapshot_carries_it()
    {
        var (context, unitOfWork) = NewUnitOfWork();
        var settings = await unitOfWork.InstanceSettingsRepository.GetAsync();
        settings.Update("UTC", Limits.Default, Retention.Default, QuietHours.Default, DailyDigest.Default, "Luis Felipe");
        await unitOfWork.CommitAsync();
        await context.DisposeAsync();

        var (reader, readerUnitOfWork) = NewUnitOfWork();
        var snapshot = await readerUnitOfWork.InstanceSettingsRepository.GetSnapshotAsync();

        Assert.Equal("Luis Felipe", snapshot.AuthorName);
        Assert.Equal("Luis Felipe", (await readerUnitOfWork.InstanceSettingsRepository.GetAsync()).AuthorName);
        await reader.DisposeAsync();
    }

    [Fact]
    public async Task Missing_row_is_created_with_defaults_and_persisted_on_commit()
    {
        var (context, unitOfWork) = NewUnitOfWork();

        var settings = await unitOfWork.InstanceSettingsRepository.GetAsync();
        await unitOfWork.CommitAsync();
        await context.DisposeAsync();

        var (reader, readerUnitOfWork) = NewUnitOfWork();
        var loaded = await readerUnitOfWork.InstanceSettingsRepository.GetAsync();
        Assert.Equal(settings.Id, loaded.Id);
        Assert.Equal(2, loaded.Limits.MaxConcurrentRuns);
        Assert.Equal(1, await reader.Set<ExtendFile.Noctua.Domain.Modules.Settings.Aggregates.InstanceSettings>().CountAsync());
        await reader.DisposeAsync();
    }

    [Fact]
    public async Task Every_value_survives_a_round_trip_through_the_database()
    {
        var destination = Guid.NewGuid();
        var (context, unitOfWork) = NewUnitOfWork();
        var settings = await unitOfWork.InstanceSettingsRepository.GetAsync();
        settings.Update(
            "America/Sao_Paulo",
            Limits.Create(10, 4, 2, 7, 12, 1, 48).Value,
            Retention.Create(14, 3).Value,
            QuietHours.Create(true, new TimeOnly(22, 30), new TimeOnly(6, 15)).Value,
            DailyDigest.Create(true, new TimeOnly(9, 45), DigestDestinationKind.TodoList, destination).Value);
        settings.CompleteSetup("America/Sao_Paulo", FakeClock.DefaultNow);
        await unitOfWork.CommitAsync();
        await context.DisposeAsync();

        var (reader, readerUnitOfWork) = NewUnitOfWork();
        var loaded = (await readerUnitOfWork.InstanceSettingsRepository.GetAsync()).ToSnapshot();

        Assert.Equal("America/Sao_Paulo", loaded.TimeZoneId);
        Assert.Equal(Limits.Create(10, 4, 2, 7, 12, 1, 48).Value, loaded.Limits);
        Assert.Equal(Retention.Create(14, 3).Value, loaded.Retention);
        Assert.Equal(QuietHours.Create(true, new TimeOnly(22, 30), new TimeOnly(6, 15)).Value, loaded.QuietHours);
        Assert.Equal(DailyDigest.Create(true, new TimeOnly(9, 45), DigestDestinationKind.TodoList, destination).Value, loaded.DailyDigest);
        await reader.DisposeAsync();
    }

    [Fact]
    public async Task Changing_only_a_value_object_still_bumps_the_aggregate_version()
    {
        var (context, unitOfWork) = NewUnitOfWork();
        var settings = await unitOfWork.InstanceSettingsRepository.GetAsync();
        await unitOfWork.CommitAsync();
        var versionBefore = settings.Version;

        settings.Update("UTC", Limits.Create(5, 9, 3, 5, 5, 3, 24).Value, Retention.Default, QuietHours.Default, DailyDigest.Default);
        await unitOfWork.CommitAsync();

        Assert.Equal(versionBefore + 1, settings.Version);
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Snapshot_is_served_from_cache_until_it_is_invalidated()
    {
        var (readerContext, readerUnitOfWork) = NewUnitOfWork();
        await readerUnitOfWork.InstanceSettingsRepository.GetAsync();
        await readerUnitOfWork.CommitAsync();

        var first = await readerUnitOfWork.InstanceSettingsRepository.GetSnapshotAsync();
        Assert.Equal(2, first.Limits.MaxConcurrentRuns);
        Assert.True(_cache.TryGet(out _));

        var (writerContext, writerUnitOfWork) = NewUnitOfWork();
        var settings = await writerUnitOfWork.InstanceSettingsRepository.GetAsync();
        settings.Update("UTC", Limits.Create(5, 6, 3, 5, 5, 3, 24).Value, Retention.Default, QuietHours.Default, DailyDigest.Default);
        await writerUnitOfWork.CommitAsync();

        var stale = await readerUnitOfWork.InstanceSettingsRepository.GetSnapshotAsync();
        Assert.Equal(2, stale.Limits.MaxConcurrentRuns);

        _cache.Invalidate();
        Assert.False(_cache.TryGet(out _));
        var fresh = await readerUnitOfWork.InstanceSettingsRepository.GetSnapshotAsync();
        Assert.Equal(6, fresh.Limits.MaxConcurrentRuns);

        await readerContext.DisposeAsync();
        await writerContext.DisposeAsync();
    }

    [Fact]
    public async Task Updated_event_handler_invalidates_the_cache()
    {
        var (context, unitOfWork) = NewUnitOfWork();
        await unitOfWork.InstanceSettingsRepository.GetAsync();
        await unitOfWork.CommitAsync();
        await unitOfWork.InstanceSettingsRepository.GetSnapshotAsync();
        Assert.True(_cache.TryGet(out _));

        await new InstanceSettingsUpdatedEventHandler(_cache).Handle(new InstanceSettingsUpdated(), CancellationToken.None);

        Assert.False(_cache.TryGet(out _));
        await context.DisposeAsync();
    }

    [Fact]
    public async Task Cached_snapshot_is_immutable_data_not_a_tracked_entity()
    {
        var (context, unitOfWork) = NewUnitOfWork();
        await unitOfWork.InstanceSettingsRepository.GetAsync();
        await unitOfWork.CommitAsync();
        context.ChangeTracker.Clear();

        await unitOfWork.InstanceSettingsRepository.GetSnapshotAsync();

        Assert.Empty(context.ChangeTracker.Entries());
        await context.DisposeAsync();
    }
}
