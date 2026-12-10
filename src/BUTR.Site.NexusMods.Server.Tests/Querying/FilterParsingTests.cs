using BUTR.Site.NexusMods.Querying;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Server.Tests.Querying;

/// <summary>
/// The filter/sort query-string DSL parses untrusted HTTP input. These tests pin the guards that make malformed input
/// degrade to "skip this filter" instead of throwing. Runs against an in-memory <see cref="IQueryable{T}"/>:
/// <c>WithFilter</c> parses and builds predicates eagerly, so a parse-time crash surfaces on the call regardless of
/// enumeration.
/// </summary>
public class FilterParsingTests
{
    private sealed class Row
    {
        public string Name { get; init; } = string.Empty;
        public int Age { get; init; }
        public char Initial { get; init; }
    }

    private static IQueryable<Row> Data() => new[]
    {
        new Row { Name = "alpha", Age = 1, Initial = 'a' },
        new Row { Name = "beta", Age = 2, Initial = 'b' },
    }.AsQueryable();

    private static PagingQuery Filter(string? filters) => new()
    {
        Filters = filters,
        Sorts = null,
        Page = 1,
        PageSize = 10,
    };

    [Theory]
    [InlineData("name")]              // no operator: empty Values
    [InlineData("(foo)")]             // group with no operator/value
    [InlineData("(a|b")]              // unclosed group
    [InlineData("==value")]           // no field name
    [InlineData("Initial==")]         // char property, empty value
    [InlineData("Age==notanumber")]   // int property, unparseable value
    [InlineData("Missing==x")]        // unknown property
    public void WithFilter_DoesNotThrow_OnMalformedInput(string filters)
    {
        var ex = Record.Exception(() => Data().WithFilter(Filter(filters)).ToList());
        Assert.Null(ex);
    }

    [Fact]
    public void WithFilter_FiltersByField_WhenValid()
    {
        var result = Data().WithFilter(Filter("Name==alpha")).ToList();

        Assert.Single(result);
        Assert.Equal("alpha", result[0].Name);
    }

    [Theory]
    [InlineData("Name@=*ALP", "alpha")]           // case-insensitive contains
    [InlineData("Name==*BETA", "beta")]           // case-insensitive equals
    [InlineData("Name_=*AL", "alpha")]            // case-insensitive starts with
    [InlineData("Name!_=al", "beta")]             // negated starts with
    [InlineData("Name!_-=ta", "alpha")]           // negated ends with
    [InlineData("Name!@=lph", "beta")]            // negated contains
    [InlineData("Name@=lph|eta", "alpha,beta")]   // values are ORed
    [InlineData("(Name|Missing)@=eta", "beta")]   // names are ORed; unknown names are skipped
    [InlineData("Name!@=lph|eta", "")]            // a negated term matches none of its values
    [InlineData("Age!=1|2", "")]                  // not-equals over several values
    [InlineData("Age==2|notanumber", "beta")]     // an unparseable value is skipped, not the whole term
    public void WithFilter_AppliesOperatorModifiersAndAlternatives(string filters, string expected)
    {
        var result = Data().WithFilter(Filter(filters)).Select(x => x.Name).ToList();

        Assert.Equal(expected.Split(',', StringSplitOptions.RemoveEmptyEntries), result);
    }

    [Fact]
    public void WithFilter_IsNoOp_WhenFiltersNull()
    {
        var result = Data().WithFilter(Filter(null)).ToList();

        Assert.Equal(2, result.Count);
    }
}