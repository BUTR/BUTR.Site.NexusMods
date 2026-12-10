using System;

namespace BUTR.Site.NexusMods.Querying;

/// <summary>
/// CLR stubs mapped to PostgreSQL window functions by the persistence layer's model configuration;
/// never executable, usable only inside an EF Core query that translates to SQL.
/// </summary>
/// <remarks>
/// Lives here rather than in the persistence project because the query handlers that project these
/// into a <c>Select</c> cannot reference persistence, and because
/// <see cref="PagingQueryableExtensions.PagingWithWindowTotalAsync"/> is the consumer.
/// </remarks>
public static class PostgresWindowFunctions
{
    /// <summary>
    /// Translates to <c>(count(*) OVER ())::int</c>: the row count of the whole result set, evaluated
    /// after WHERE/GROUP BY/HAVING and before ORDER BY/LIMIT, that is, the paging total in the same query
    /// as the page. Only correct while every filter lands at or before HAVING of the same query level.
    /// </summary>
    public static int CountOverAll() => throw new InvalidOperationException($"{nameof(CountOverAll)} is only translatable inside an EF Core query.");
}