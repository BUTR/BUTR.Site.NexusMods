using System;

namespace BUTR.Site.NexusMods.Querying;

/// <summary>
/// CLR stubs mapped to PostgreSQL by the persistence layer's model configuration; usable only inside an EF Core query.
/// Here for the same layering reason as <see cref="PostgresWindowFunctions"/>.
/// </summary>
public static class CrashReportSqlFunctions
{
    /// <summary>
    /// The text after <c>Message: </c> on the last such line of a stored exception text, which is the innermost
    /// exception's message, cut to <paramref name="maxLength"/> characters; null when there is none.
    /// </summary>
    public static string? InnermostExceptionMessage(string exceptionText, int maxLength) =>
        throw new InvalidOperationException($"{nameof(InnermostExceptionMessage)} is only translatable inside an EF Core query.");
}
