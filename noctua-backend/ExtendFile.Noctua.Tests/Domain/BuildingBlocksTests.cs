using ExtendFile.Noctua.BuildingBlocks.Common.Class.ValueObject;
using ExtendFile.Noctua.BuildingBlocks.Pagination;
using ExtendFile.Noctua.Tests.Support;

namespace ExtendFile.Noctua.Tests.Domain;

public class BuildingBlocksTests
{
    private sealed class Money(decimal amount, string currency) : ValueObject
    {
        protected override IEnumerable<object?> GetEqualityComponents()
        {
            yield return amount;
            yield return currency;
        }
    }

    [Fact]
    public void Entities_with_same_id_are_equal()
    {
        var aggregate = TestFactories.Aggregate();
        var sameId = TestFactories.Aggregate();
        typeof(TestAggregate).BaseType!.BaseType!.GetProperty("Id")!.SetValue(sameId, aggregate.Id);

        Assert.Equal(aggregate, sameId);
        Assert.True(aggregate == sameId);
        Assert.NotEqual(aggregate, TestFactories.Aggregate());
    }

    [Fact]
    public void Value_objects_compare_by_components()
    {
        Assert.Equal(new Money(10, "BRL"), new Money(10, "BRL"));
        Assert.True(new Money(10, "BRL") != new Money(10, "USD"));
        Assert.Equal(new Money(10, "BRL").GetHashCode(), new Money(10, "BRL").GetHashCode());
    }

    [Fact]
    public void Aggregate_collects_and_clears_domain_events()
    {
        var aggregate = TestAggregate.Create("Pesquisa", FakeClock.DefaultNow);
        aggregate.Rename("Pesquisa diária");

        Assert.Collection(aggregate.DomainEvents,
            e => Assert.IsType<TestAggregateCreated>(e),
            e => Assert.IsType<TestAggregateRenamed>(e));

        aggregate.ClearDomainEvents();
        Assert.Empty(aggregate.DomainEvents);
    }

    [Theory]
    [InlineData(1, 20, 1, 20, 0)]
    [InlineData(0, 0, 1, 20, 0)]
    [InlineData(-3, 500, 1, 100, 0)]
    [InlineData(3, 10, 3, 10, 20)]
    public void Pagination_applies_defaults_and_limits(int page, int pageSize, int finalPage, int finalSize, int skip)
    {
        var pagination = new PaginationParams { Page = page, PageSize = pageSize };

        Assert.Equal(finalPage, pagination.FinalPage);
        Assert.Equal(finalSize, pagination.FinalSize);
        Assert.Equal(skip, pagination.Skip);
    }

    [Fact]
    public void Pagination_default_page_size_is_20()
    {
        Assert.Equal(20, new PaginationParams().FinalSize);
    }
}
