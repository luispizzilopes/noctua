using ExtendFile.Noctua.Infrastructure.Interceptor;
using ExtendFile.Noctua.Infrastructure.Services.Settings;
using Microsoft.Extensions.Caching.Memory;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests;

/// <summary>Montagem de objetos usados em vários testes (mesmo papel do TestFactories do Kerdos).</summary>
public static class TestFactories
{
    public static TestAggregate Aggregate(string name = "Pesquisa diária", DateTime? createdAt = null)
    {
        var aggregate = TestAggregate.Create(name, createdAt ?? FakeClock.DefaultNow);
        aggregate.ClearDomainEvents();
        return aggregate;
    }

    public static (TestDbContext Context, ExtendFile.Noctua.Infrastructure.UnitOfWork.UnitOfWork UnitOfWork, RecordingPublisher Publisher)
        UnitOfWork(string databasePath, Func<object, Task>? onPublish = null)
    {
        var buffer = new DomainEventsBuffer();
        var context = TestDbContext.Create(databasePath, buffer);
        var publisher = new RecordingPublisher(onPublish);
        var cache = new InstanceSettingsCache(new MemoryCache(new MemoryCacheOptions()));
        var unitOfWork = new ExtendFile.Noctua.Infrastructure.UnitOfWork.UnitOfWork(context, buffer, publisher, cache);
        return (context, unitOfWork, publisher);
    }
}
