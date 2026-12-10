using BUTR.Site.NexusMods.Domain.Exceptions;

namespace BUTR.Site.NexusMods.Application.Shared;

internal static class OrThrowExtensions
{
    public static async Task<T> OrThrowFailureAsync<T>(this Task<T?> task, string message) where T : class
        => await task ?? throw new FailureException(message);
}