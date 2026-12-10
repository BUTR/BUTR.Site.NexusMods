using System;
using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Domain.Helpers;

/// <summary>
/// Orders strings the way the database's <c>natural</c> collation does (ICU <c>und-u-kn-true</c>): runs of
/// digits compare as numbers rather than character by character, so <c>v1.2.9</c> comes before
/// <c>v1.2.11</c> where an ordinal comparison puts it after.
/// </summary>
/// <remarks>
/// Rollup arrays written from C# must end up in the same order as the SQL that backfills them.
/// Ordinal outside digit runs, which matches the root locale for the ASCII version and id strings this is
/// used on; it is not a general replacement for ICU collation on arbitrary user text.
/// </remarks>
public sealed class NaturalStringComparer : IComparer<string>
{
    public static readonly NaturalStringComparer Instance = new();

    private NaturalStringComparer() { }

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y)) return 0;
        if (x is null) return -1;
        if (y is null) return 1;

        int i = 0, j = 0;
        while (i < x.Length && j < y.Length)
        {
            if (char.IsAsciiDigit(x[i]) && char.IsAsciiDigit(y[j]))
            {
                var xRun = DigitRun(x, i);
                var yRun = DigitRun(y, j);

                var byValue = CompareDigitRuns(x.AsSpan(i, xRun), y.AsSpan(j, yRun));
                if (byValue != 0) return byValue;

                i += xRun;
                j += yRun;
                continue;
            }

            var byChar = x[i].CompareTo(y[j]);
            if (byChar != 0) return byChar;

            i++;
            j++;
        }

        // One is a prefix of the other: the shorter sorts first.
        return (x.Length - i).CompareTo(y.Length - j);
    }

    private static int DigitRun(string value, int start)
    {
        var end = start;
        while (end < value.Length && char.IsAsciiDigit(value[end])) end++;
        return end - start;
    }

    /// <summary>
    /// Compares two digit runs by numeric value without parsing, so a run longer than any integer type
    /// still compares correctly. Leading zeros do not change the value and only break an exact tie; that
    /// tie-break keeps this a total order, so sorting is stable for values like <c>1.01</c> vs <c>1.1</c>.
    /// </summary>
    private static int CompareDigitRuns(ReadOnlySpan<char> x, ReadOnlySpan<char> y)
    {
        var xTrimmed = x.TrimStart('0');
        var yTrimmed = y.TrimStart('0');

        if (xTrimmed.Length != yTrimmed.Length) return xTrimmed.Length - yTrimmed.Length;

        var byDigits = xTrimmed.SequenceCompareTo(yTrimmed);
        if (byDigits != 0) return byDigits;

        // Equal value: more leading zeros sorts first, matching how ICU breaks the same tie.
        return y.Length - x.Length;
    }
}