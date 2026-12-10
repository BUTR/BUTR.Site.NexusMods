using BUTR.Site.NexusMods.Parsing.ModuleManifests;
using BUTR.Site.NexusMods.Parsing.NexusMods;

namespace BUTR.Site.NexusMods.Parsing.Contracts;

/// <summary>An exception rebuilt from a <see cref="ParseErrorModel"/>; it reports the original type and message.</summary>
public sealed class ParsingException(ParseErrorKind kind, string type, string message, Exception? innerException) : Exception(message, innerException)
{
    public ParseErrorKind Kind { get; } = kind;

    public string OriginalType { get; } = type;

    public override string ToString() => InnerException is null
        ? $"{OriginalType}: {Message}"
        : $"{OriginalType}: {Message}{Environment.NewLine} ---> {InnerException}";
}

public static class ParseErrors
{
    public const int MaxDepth = 8;
    public const int MaxMessageLength = 4096;

    /// <summary>A read that failed on the network rather than on the bytes, anywhere in the inner chain.</summary>
    public static bool IsTransient(Exception? e)
    {
        for (; e is not null; e = e.InnerException)
        {
            if (e is HttpRangeReadException or HttpRequestException or TimeoutException or OperationCanceledException or ParsingException { Kind: ParseErrorKind.Transient })
                return true;
        }
        return false;
    }

    public static ParseErrorModel From(Exception exception) => From(exception, 0);

    private static ParseErrorModel From(Exception exception, int depth) => new()
    {
        Kind = exception switch
        {
            ManifestParseBudgetExceededException or ParsingException { Kind: ParseErrorKind.BudgetExceeded } => ParseErrorKind.BudgetExceeded,
            ParsingException { Kind: var kind } => kind,
            HttpRangeReadException or HttpRequestException or TimeoutException or OperationCanceledException => ParseErrorKind.Transient,
            _ => ParseErrorKind.Error,
        },
        Type = exception is ParsingException remote ? remote.OriginalType : exception.GetType().FullName ?? exception.GetType().Name,
        Message = Truncate(exception.Message),
        Inner = exception.InnerException is { } inner && depth + 1 < MaxDepth ? From(inner, depth + 1) : null,
    };

    /// <summary>
    /// Rebuilds the exception the worker caught. A blown budget comes back as <see cref="ManifestParseBudgetExceededException"/>;
    /// anything else as <see cref="ParsingException"/>. Messages are cut to <see cref="MaxMessageLength"/> and the chain
    /// to <see cref="MaxDepth"/>, as the model may come from another process.
    /// </summary>
    public static Exception ToException(ParseErrorModel error) => ToException(error, 0);

    private static Exception ToException(ParseErrorModel error, int depth)
    {
        var message = Truncate(error.Message ?? string.Empty);
        var inner = error.Inner is { } next && depth + 1 < MaxDepth ? ToException(next, depth + 1) : null;
        return error.Kind == ParseErrorKind.BudgetExceeded
            ? new ManifestParseBudgetExceededException(message)
            : new ParsingException(Enum.IsDefined(error.Kind) ? error.Kind : ParseErrorKind.Error, Truncate(error.Type ?? string.Empty, 256), message, inner);
    }

    private static string Truncate(string value, int max = MaxMessageLength) => value.Length <= max ? value : value[..max];
}
