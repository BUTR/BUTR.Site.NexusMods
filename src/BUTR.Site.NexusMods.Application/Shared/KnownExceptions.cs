using BUTR.Site.NexusMods.Domain.Exceptions;

using System.Data.Common;

using Vogen;

namespace BUTR.Site.NexusMods.Application.Shared;

/// <summary>
/// Client-caused failures that escape as infrastructure exceptions: a safety net that maps them to 4xx instead of
/// an unhandled 500. Specific handlers should still prevent them.
/// </summary>
public static class KnownExceptions
{
    public const string UniqueViolation = "23505";
    public const string CheckViolation = "23514";
    public const string NotNullViolation = "23502";
    public const string StringDataRightTruncation = "22001";
    public const string CharacterNotInRepertoire = "22021";

    public static string? SqlStateOf(Exception? exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is DbException { SqlState: { } sqlState })
                return sqlState;
        }
        return null;
    }

    public static bool IsUniqueViolation(Exception? exception) => SqlStateOf(exception) == UniqueViolation;

    public static DomainException? ToDomainException(Exception exception)
    {
        if (Find<ValueObjectValidationException>(exception) is { } vogen)
        {
            return vogen.Message.StartsWith("Use of uninitialized", StringComparison.Ordinal)
                ? new InvalidInputException("A required value is missing.")
                : new InvalidInputException("A value is invalid.");
        }

        return SqlStateOf(exception) switch
        {
            UniqueViolation => new ConflictException("This already exists or was changed at the same time. Refresh and try again."),
            CheckViolation => new InvalidInputException("A value is outside the allowed range."),
            NotNullViolation => new InvalidInputException("A required value is missing."),
            StringDataRightTruncation => new InvalidInputException("A value is too long."),
            CharacterNotInRepertoire => new InvalidInputException("A text value contains a character that cannot be stored."),
            _ => null,
        };
    }

    private static T? Find<T>(Exception? exception) where T : Exception
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is T match)
                return match;
        }
        return null;
    }
}
