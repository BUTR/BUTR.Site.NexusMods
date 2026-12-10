using System;
using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Server.CrashReport.v14.Extensions;

internal static class EnumerableExtensions
{
    public static int IndexOf<T>(this IEnumerable<T> source, Predicate<T> predicate)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(predicate);

        var index = 0;
        foreach (var item in source)
        {
            if (predicate(item))
                return index;

            index += 1;
        }

        return -1;
    }
}