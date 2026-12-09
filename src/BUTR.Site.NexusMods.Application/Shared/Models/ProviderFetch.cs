using System.Diagnostics.CodeAnalysis;
using System.Net;

namespace BUTR.Site.NexusMods.Application.Shared.Models;

/// <summary>
/// A provider read whose failure is classified: a transient one (429, 408, 5xx, timeout, network error) may succeed on
/// a later run, any other will not.
/// </summary>
public readonly record struct ProviderFetch<T>(T? Value, bool IsTransientFailure) where T : class
{
    [MemberNotNullWhen(true, nameof(Value))]
    public bool IsSuccess => Value is not null;

    public static ProviderFetch<T> Success(T value) => new(value, false);
    public static ProviderFetch<T> Failed() => new(null, false);
    public static ProviderFetch<T> Transient() => new(null, true);
    public static ProviderFetch<T> FromStatus(HttpStatusCode status) => new(null, ProviderFetch.IsTransientStatus(status));
}

public static class ProviderFetch
{
    public static bool IsTransientStatus(HttpStatusCode status) =>
        status is HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout || (int) status >= 500;
}
