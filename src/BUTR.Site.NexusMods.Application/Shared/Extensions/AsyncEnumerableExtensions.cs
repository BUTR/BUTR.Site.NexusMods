using JetBrains.Annotations;

using System.Runtime.CompilerServices;

namespace BUTR.Site.NexusMods.Application.Shared.Extensions;

public static class AsyncEnumerableExtensions
{
    [MustDisposeResource]
    private static ConfiguredCancelableAsyncEnumerable<T>.Enumerator GetConfiguredAsyncEnumerator<T>(this IAsyncEnumerable<T> enumerable, bool continueOnCapturedContext, CancellationToken ct)
    {
        return enumerable.ConfigureAwait(continueOnCapturedContext).WithCancellation(ct).GetAsyncEnumerator();
    }

    public static async IAsyncEnumerable<IReadOnlyCollection<TSource>> ChunkAsync<TSource>(this IAsyncEnumerable<TSource> source, int size, [EnumeratorCancellation] CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);

        await using var e = source.GetConfiguredAsyncEnumerator(false, ct);
        var buffer = new List<TSource>(size);
        while (await e.MoveNextAsync())
        {
            buffer.Add(e.Current);
            if (buffer.Count >= size)
            {
                yield return buffer;
                buffer = new List<TSource>(size);
            }
        }

        if (buffer.Count > 0)
        {
            yield return buffer;
        }
    }
}