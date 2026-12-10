using BUTR.Site.NexusMods.Domain.Exceptions;

using System.Diagnostics.CodeAnalysis;

namespace BUTR.Site.NexusMods.Domain.Results;

public class Result
{
    public static implicit operator Result(DomainException exception)
    {
        return new()
        {
            Error = exception,
        };
    }

    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    [MemberNotNullWhen(true, nameof(Error))]
    public bool IsFailure => !IsSuccess;

    public required DomainException? Error { get; init; }

    public static Result Success() => new()
    {
        Error = null,
    };
}

public class Result<T>
{
    public static implicit operator Result<T>(T result) => new()
    {
        Value = result ?? throw new ArgumentNullException(nameof(result), "A successful result requires a non-null value."),
        Error = null,
    };

    public static implicit operator Result<T>(DomainException exception)
    {
        return new()
        {
            Value = default,
            Error = exception,
        };
    }

    public static implicit operator Result<T>(Result result)
    {
        return new()
        {
            Value = default,
            Error = result.Error,
        };
    }

    public required T? Value { get; init; }

    [MemberNotNullWhen(true, nameof(Value))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool IsSuccess => Error is null;

    [MemberNotNullWhen(false, nameof(Value))]
    [MemberNotNullWhen(true, nameof(Error))]
    public bool IsFailure => !IsSuccess;

    public required DomainException? Error { get; init; }
}