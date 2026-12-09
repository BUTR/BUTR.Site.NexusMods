using System.Text.RegularExpressions;

namespace BUTR.Site.NexusMods.Querying.Paging;

public partial record PagingQuery
{
    [GeneratedRegex(@"(?<!($|[^\\])(\\\\)*?\\),\s*")]
    private static partial Regex EscapedCommaPattern();

    /// <summary>
    /// Escaped comma, e.g. inside a filter string.
    /// </summary>
    private const string EscapedComma = @"\,";

    public required string? Filters { get; init; }
    public required string? Sorts { get; init; }
    public required uint Page { get; init; }
    public required uint PageSize { get; init; }

    internal List<FilterTerm> GetFiltersParsed()
    {
        if (Filters == null)
            return [];

        var value = new List<FilterTerm>();
        foreach (var filter in EscapedCommaPattern().Split(Filters))
        {
            if (string.IsNullOrWhiteSpace(filter))
            {
                continue;
            }

            var filterValue = filter.Replace(EscapedComma, ",");

            if (filter.StartsWith('('))
            {
                var closeParenIndex = filterValue.LastIndexOf(')');
                if (closeParenIndex < 0)
                    continue; // malformed group: no closing ')'

                var filterOpAndVal = filterValue[(closeParenIndex + 1)..];
                if (string.IsNullOrEmpty(filterOpAndVal))
                    continue; // group has no operator/value; also avoids Replace("", "") throwing

                var subFilters = filterValue.Replace(filterOpAndVal, "").Replace("(", "").Replace(")", "");
                var filterTerm = new FilterTerm(subFilters + filterOpAndVal);
                value.Add(filterTerm);
            }
            else
            {
                var filterTerm = new FilterTerm(filterValue);
                value.Add(filterTerm);
            }
        }

        return value;
    }

    internal List<SortTerm> GetSortsParsed()
    {
        if (Sorts == null)
            return [];

        var value = new List<SortTerm>();
        foreach (var sort in EscapedCommaPattern().Split(Sorts))
        {
            if (string.IsNullOrWhiteSpace(sort)) continue;

            var sortTerm = new SortTerm(sort);

            if (value.All(s => s.Name != sortTerm.Name))
            {
                value.Add(sortTerm);
            }
        }

        return value;
    }
}

public interface IPagingResponse<TResult>;

public record PagingStartTimeResponse<TResult> : IPagingResponse<TResult>
{
    public required ulong StartTime { get; init; }
}

public record PagingMetadataResponse<TResult> : PagingMetadata, IPagingResponse<TResult>;

public record PagingItemsResponse<TResult> : IPagingResponse<TResult>
{
    public required IAsyncEnumerable<TResult> Items { get; init; }
}