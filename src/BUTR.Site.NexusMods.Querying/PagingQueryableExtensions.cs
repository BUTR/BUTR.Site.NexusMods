using BUTR.Site.NexusMods.Querying.Paging;

using Microsoft.EntityFrameworkCore;

using System.Diagnostics;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace BUTR.Site.NexusMods.Querying;

/// <summary>
/// Pagination executed directly on a composed <see cref="IQueryable{T}"/>. Lifted out of the persistence
/// unit-of-work so any layer that composes queries with EF Core can paginate without a repository seam.
/// The provider-specific machinery (filter/sort building, EF model reflection) stays isolated in this project.
/// </summary>
public static class PagingQueryableExtensions
{
    private const uint MinPageSize = 5;
    private const uint MaxPageSize = 500;

    private static readonly MethodInfo QueryableContainsMethod = typeof(Queryable)
        .GetMethods(BindingFlags.Public | BindingFlags.Static)
        .Single(m => m.Name == nameof(Queryable.Contains) && m.GetParameters().Length == 2);

    extension<TSource>(IQueryable<TSource> dbQuery) where TSource : class
    {
        /// <summary>
        /// Paging with a COUNT and a page query. <paramref name="defaultSort"/> orders the page when the
        /// request names no known sort and is always the final tiebreaker, so it must be unique; otherwise
        /// use the overload that takes a unique key.
        /// </summary>
        public Task<Paging<TSource>> PagingAsync<TProperty>(PagingQuery query, Expression<Func<TSource, TProperty>>? defaultSort, CancellationToken ct) =>
            PagingCoreAsync(dbQuery, query, defaultSort, null, ct);

        /// <summary>
        /// Paging with a COUNT and a page query, for sources whose default sort is not unique.
        /// <paramref name="uniqueKey"/> is a member or an anonymous object of members (<c>x =&gt; new { x.A, x.B }</c>)
        /// that together identify a row; it is appended as the final tiebreaker.
        /// </summary>
        public Task<Paging<TSource>> PagingAsync<TProperty, TKey>(PagingQuery query, Expression<Func<TSource, TProperty>>? defaultSort, Expression<Func<TSource, TKey>> uniqueKey, CancellationToken ct) =>
            PagingCoreAsync(dbQuery, query, defaultSort, uniqueKey, ct);

        /// <summary>
        /// Paging where the page rows are located by a narrow key-only sort and refetched by key in the
        /// same command: <c>WHERE key IN (SELECT key ... ORDER BY sort LIMIT n OFFSET m)</c>. A plain paged
        /// query carries the full projection through the sort node, which is costly when the sort column is
        /// computed (a join or COALESCE) rather than indexed; the deferred form sorts only the key and the
        /// sort expression, and EF prunes the unused projection members from the inner subquery.
        /// </summary>
        /// <remarks>
        /// <paramref name="keySelector"/> must select a unique key; a duplicate key would make the outer
        /// fetch return more rows than the page. It is also the final tiebreaker of the sort.
        /// </remarks>
        public async Task<Paging<TSource>> PagingDeferredAsync<TProperty, TKey>(PagingQuery query, Expression<Func<TSource, TProperty>>? defaultSort, Expression<Func<TSource, TKey>> keySelector, CancellationToken ct)
        {
            var startTime = Stopwatch.GetTimestamp();

            var filteredQuery = dbQuery.FilterAndSort(query, defaultSort, keySelector);
            var (page, pageSize, offset) = PageWindow(query);

            var count = await filteredQuery.CountAsync(ct);
            var items = await filteredQuery.DeferredPage(offset, (int) pageSize, keySelector).ToArrayAsync(ct);

            return new()
            {
                StartTime = startTime,
                Items = items,
                Metadata = new()
                {
                    PageSize = pageSize,
                    CurrentPage = page,
                    TotalCount = (uint) count,
                    TotalPages = (uint) Math.Ceiling((double) count / (double) pageSize),
                }
            };
        }

        /// <summary>
        /// The query composition behind <see cref="PagingDeferredAsync"/>, exposed so SQL-shape tests can
        /// assert the inner subquery is emitted (and pruned) without a database.
        /// </summary>
        public IQueryable<TSource> DeferredPage<TKey>(int offset, int take, Expression<Func<TSource, TKey>> keySelector)
        {
            // The inner Select gets its own copy of the key selector: sharing one ParameterExpression
            // between the subquery's lambda and the outer predicate breaks EF's lambda remapping.
            var innerParameter = Expression.Parameter(typeof(TSource), "inner");
            var innerKeySelector = Expression.Lambda<Func<TSource, TKey>>(
                new ReplaceParameter(keySelector.Parameters[0], innerParameter).Visit(keySelector.Body),
                innerParameter);
            var pageKeys = dbQuery.Skip(offset).Take(take).Select(innerKeySelector);
            // The subquery is embedded via its expression tree, not as a constant: EF client-evaluates
            // a constant IQueryable during translation (a hidden synchronous query per execution),
            // whereas the tree is inlined as a real IN (SELECT ... LIMIT ...) subquery.
            var contains = Expression.Call(
                QueryableContainsMethod.MakeGenericMethod(typeof(TKey)),
                pageKeys.Expression,
                keySelector.Body);
            return dbQuery.Where(Expression.Lambda<Func<TSource, bool>>(contains, keySelector.Parameters));
        }

        /// <summary>
        /// Paging in a single round trip, for sources that carry their own total through
        /// <see cref="PostgresWindowFunctions.CountOverAll"/>. Use where the COUNT is as expensive as the
        /// page itself (a grouped aggregation), so paging does not run it twice. Where the page is a cheap
        /// indexed scan, prefer <c>PagingAsync</c>: the window function forces the whole result set to be
        /// produced, which removes the LIMIT's early exit.
        /// </summary>
        /// <remarks>
        /// The total is only correct while every filter lands at or before HAVING of the same query level.
        /// A filter EF wraps in an outer SELECT is applied after the window and under-reports the total;
        /// assert the total against <c>CountAsync</c> in a test for each supported filter.
        /// </remarks>
        /// <param name="uniqueKey">Identifies a row; appended as the final tiebreaker of the sort.</param>
        /// <param name="totalSelector">Reads the window total off a materialised row.</param>
        /// <param name="selector">Maps the row (which carries the total) to the model returned to callers.</param>
        public async Task<Paging<TResult>> PagingWithWindowTotalAsync<TProperty, TKey, TResult>(
            PagingQuery query,
            Expression<Func<TSource, TProperty>>? defaultSort,
            Expression<Func<TSource, TKey>> uniqueKey,
            Func<TSource, int> totalSelector,
            Func<TSource, TResult> selector,
            CancellationToken ct)
        {
            var startTime = Stopwatch.GetTimestamp();

            var filteredQuery = dbQuery.FilterAndSort(query, defaultSort, uniqueKey);
            var (page, pageSize, offset) = PageWindow(query);

            var items = await filteredQuery.Skip(offset).Take((int) pageSize).ToArrayAsync(ct);

            // A window function emits nothing when there are no rows, so an empty page carries no total.
            // Page 1 empty means the result set is empty; past the end it takes a COUNT to say how far past.
            var count = items.Length > 0
                ? totalSelector(items[0])
                : page == 1u
                    ? 0
                    : await filteredQuery.CountAsync(ct);

            return new()
            {
                StartTime = startTime,
                Items = Array.ConvertAll(items, x => selector(x)),
                Metadata = new()
                {
                    PageSize = pageSize,
                    CurrentPage = page,
                    TotalCount = (uint) count,
                    TotalPages = (uint) Math.Ceiling((double) count / (double) pageSize),
                }
            };
        }

        public async IAsyncEnumerable<IPagingResponse<TSource>> PagingStreamAsync<TProperty>(PagingQuery query, Expression<Func<TSource, TProperty>>? defaultSort, [EnumeratorCancellation] CancellationToken ct)
        {
            var startTime = Stopwatch.GetTimestamp();

            var filteredQuery = dbQuery.FilterAndSort(query, defaultSort, null);
            var (page, pageSize, offset) = PageWindow(query);

            var count = await filteredQuery.CountAsync(ct);

            yield return new PagingStartTimeResponse<TSource>
            {
                StartTime = (ulong) startTime,
            };

            yield return new PagingMetadataResponse<TSource>
            {
                PageSize = pageSize,
                CurrentPage = page,
                TotalCount = (uint) count,
                TotalPages = (uint) Math.Ceiling((double) count / (double) pageSize),
            };

            yield return new PagingItemsResponse<TSource>
            {
                Items = EntityFrameworkQueryableExtensions.AsAsyncEnumerable(filteredQuery.Skip(offset).Take((int) pageSize)),
            };
        }

        public async Task<Paging<TSource>> PagingGroupedAsync<TProperty>(PagingQuery query, Expression<Func<TSource, TProperty>>? defaultSort, CancellationToken ct)
        {
            var startTime = Stopwatch.GetTimestamp();

            var filteredQuery = dbQuery.FilterAndSort(query, defaultSort, null);
            var (page, pageSize, offset) = PageWindow(query);

            var response = await filteredQuery.GroupBy(_ => 1).Select(x => new
            {
                PageItems = x.Skip(offset).Take((int) pageSize).ToArray(),
                Total = x.Count()
            }).FirstAsync(cancellationToken: ct);

            return new()
            {
                StartTime = startTime,
                Items = response.PageItems,
                Metadata = new()
                {
                    PageSize = pageSize,
                    CurrentPage = page,
                    TotalCount = (uint) response.Total,
                    TotalPages = (uint) Math.Ceiling((double) response.Total / (double) pageSize),
                }
            };
        }

        public async IAsyncEnumerable<IPagingResponse<TSource>> PagingStreamGroupedAsync<TProperty>(PagingQuery query, Expression<Func<TSource, TProperty>>? defaultSort, [EnumeratorCancellation] CancellationToken ct)
        {
            var startTime = Stopwatch.GetTimestamp();

            var filteredQuery = dbQuery.FilterAndSort(query, defaultSort, null);
            var (page, pageSize, offset) = PageWindow(query);

            var response = await filteredQuery.GroupBy(_ => 1).Select(x => new
            {
                PageItems = x.Skip(offset).Take((int) pageSize),
                Total = x.Count(),
            }).FirstAsync(cancellationToken: ct);

            yield return new PagingStartTimeResponse<TSource>
            {
                StartTime = (ulong) startTime,
            };

            yield return new PagingMetadataResponse<TSource>
            {
                PageSize = pageSize,
                CurrentPage = page,
                TotalCount = (uint) response.Total,
                TotalPages = (uint) Math.Ceiling((double) response.Total / (double) pageSize),
            };

            yield return new PagingItemsResponse<TSource>
            {
                Items = response.PageItems.ToAsyncEnumerable(),
            };
        }
    }

    private static async Task<Paging<TSource>> PagingCoreAsync<TSource>(IQueryable<TSource> dbQuery, PagingQuery query, LambdaExpression? defaultSort, LambdaExpression? uniqueKey, CancellationToken ct) where TSource : class
    {
        var startTime = Stopwatch.GetTimestamp();

        var filteredQuery = dbQuery.FilterAndSort(query, defaultSort, uniqueKey);
        var (page, pageSize, offset) = PageWindow(query);

        var count = await filteredQuery.CountAsync(ct);
        var items = await filteredQuery.Skip(offset).Take((int) pageSize).ToArrayAsync(ct);

        return new()
        {
            StartTime = startTime,
            Items = items,
            Metadata = new()
            {
                PageSize = pageSize,
                CurrentPage = page,
                TotalCount = (uint) count,
                TotalPages = (uint) Math.Ceiling((double) count / (double) pageSize),
            }
        };
    }

    private static IQueryable<TSource> FilterAndSort<TSource>(this IQueryable<TSource> dbQuery, PagingQuery query, LambdaExpression? defaultSort, LambdaExpression? uniqueKey) where TSource : class
    {
        var fallbackSorts = MemberNames(defaultSort?.Body).Concat(MemberNames(uniqueKey?.Body)).ToArray();
        return dbQuery
            .AsSingleQuery()
            .WithFilter(query)
            .WithSort(query, fallbackSorts);
    }

    private static IEnumerable<string> MemberNames(Expression? body) => body switch
    {
        MemberExpression member => [member.Member.Name],
        UnaryExpression { Operand: MemberExpression member } => [member.Member.Name],
        NewExpression @new => @new.Arguments.SelectMany(MemberNames),
        _ => [],
    };

    private static (uint Page, uint PageSize, int Offset) PageWindow(PagingQuery query)
    {
        var page = Math.Max(query.Page, 1u);
        var pageSize = Math.Clamp(query.PageSize, MinPageSize, MaxPageSize);
        // In long: uint arithmetic wraps, and a huge page would cast to a negative OFFSET.
        var offset = (int) Math.Min((page - 1L) * pageSize, int.MaxValue);
        return (page, pageSize, offset);
    }

    private sealed class ReplaceParameter(ParameterExpression from, ParameterExpression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }

    extension<TSource>(IReadOnlyList<TSource> source) where TSource : class
    {
        // In-memory pagination; shares the clamp and metadata math with the IQueryable overloads.
        public Paging<TSource> ToPaging(PagingQuery query, long startTime)
        {
            var (page, pageSize, offset) = PageWindow(query);

            var items = source.Skip(offset).Take((int) pageSize).ToArray();

            return new()
            {
                StartTime = startTime,
                Items = items,
                Metadata = new()
                {
                    PageSize = pageSize,
                    CurrentPage = page,
                    TotalCount = (uint) source.Count,
                    TotalPages = (uint) Math.Ceiling((double) source.Count / (double) pageSize),
                }
            };
        }
    }
}