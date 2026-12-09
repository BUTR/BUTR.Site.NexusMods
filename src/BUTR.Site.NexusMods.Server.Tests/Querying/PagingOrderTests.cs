using BUTR.Site.NexusMods.Querying;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Server.Tests.Querying;

/// <summary>
/// Offset paging is only stable when every page is ordered the same total way: unknown sort names must fall back to
/// the default, and a unique key must close the ordering so that ties cannot reorder between page loads.
/// </summary>
public class PagingOrderTests
{
    private sealed class Row
    {
        public int Id { get; init; }
        public string Group { get; init; } = string.Empty;
    }

    // Deliberately not in key order, with ties on Group.
    private static IQueryable<Row> Data() => new[]
    {
        new Row { Id = 3, Group = "b" },
        new Row { Id = 1, Group = "b" },
        new Row { Id = 4, Group = "a" },
        new Row { Id = 2, Group = "a" },
    }.AsQueryable();

    private static PagingQuery Query(string? sorts, uint page = 1, uint pageSize = 10) => new()
    {
        Filters = null,
        Sorts = sorts,
        Page = page,
        PageSize = pageSize,
    };

    [Theory]
    [InlineData(null)]
    [InlineData("null")]  // what the generated frontend client sends for a null sort
    [InlineData("Bogus")]
    public void WithSort_FallsBackToDefault_WhenNoSortResolves(string? sorts)
    {
        var ids = Data().WithSort(Query(sorts), new[] { "Id" }).Select(x => x.Id).ToList();

        Assert.Equal(new[] { 1, 2, 3, 4 }, ids);
    }

    [Theory]
    [InlineData("Group", new[] { 2, 4, 1, 3 })]
    [InlineData("-Group", new[] { 1, 3, 2, 4 })]
    [InlineData("Bogus,-Group", new[] { 1, 3, 2, 4 })]
    public void WithSort_BreaksTiesByUniqueKey(string sorts, int[] expected)
    {
        var ids = Data().WithSort(Query(sorts), new[] { "Id" }).Select(x => x.Id).ToList();

        Assert.Equal(expected, ids);
    }

    [Fact]
    public void WithSort_DoesNotRepeatAFallbackAlreadyRequested()
    {
        var ids = Data().WithSort(Query("-Id"), new[] { "Id" }).Select(x => x.Id).ToList();

        Assert.Equal(new[] { 4, 3, 2, 1 }, ids);
    }

    [Theory]
    [InlineData(uint.MaxValue)]
    [InlineData(1_000_000_000u)]
    public void ToPaging_ReturnsEmptyPage_WhenOffsetOverflows(uint page)
    {
        var rows = Data().ToList();

        var paging = rows.ToPaging(Query(null, page, 5), 0);

        Assert.Empty(paging.Items);
        Assert.Equal(page, paging.Metadata.CurrentPage);
    }
}
