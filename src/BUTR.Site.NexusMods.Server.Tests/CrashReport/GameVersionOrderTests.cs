using BUTR.Site.NexusMods.Domain.Helpers;

using System;
using System.Linq;

namespace BUTR.Site.NexusMods.Server.Tests.CrashReport;

/// <summary>
/// The grouped crash-report view shows the newest game build a fingerprint crashed on as the last element of
/// <c>CrashReportGroupSearchEntity.GameVersions</c>. The SQL backfill orders that array under the <c>natural</c>
/// collation (ICU <c>und-u-kn-true</c>, numeric), and the C# writers must produce the same order.
/// </summary>
public sealed class GameVersionOrderTests
{
    [Fact]
    public void OrdersPatchNumbersNumericallyNotAsText()
    {
        var versions = new[] { "v1.2.12", "v1.2.9", "v1.2.11" };

        var ordered = versions.Order(NaturalStringComparer.Instance).ToArray();

        Assert.Equal(new[] { "v1.2.9", "v1.2.11", "v1.2.12" }, ordered);
        // An ordinal sort disagrees, putting the oldest build last.
        Assert.Equal(new[] { "v1.2.11", "v1.2.12", "v1.2.9" }, versions.Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void OrdersDoubleDigitMinorsAndMajors()
    {
        Assert.Equal(
            new[] { "v1.9.0", "v1.10.0", "v2.0.0", "v10.0.0" },
            new[] { "v10.0.0", "v1.10.0", "v2.0.0", "v1.9.0" }.Order(NaturalStringComparer.Instance).ToArray());
    }

    [Fact]
    public void ComparesDigitRunsTooLongForAnIntegerType()
    {
        // 40 nines vs 41 digits: the longer run is the larger number, and nothing here parses an int.
        var forty = "v1." + new string('9', 40);
        var fortyOne = "v1." + new string('9', 41);

        Assert.True(NaturalStringComparer.Instance.Compare(forty, fortyOne) < 0);
        Assert.True(NaturalStringComparer.Instance.Compare(fortyOne, forty) > 0);
    }

    [Fact]
    public void TreatsLeadingZerosAsTheSameValueButKeepsATotalOrder()
    {
        Assert.True(NaturalStringComparer.Instance.Compare("e1.05", "e1.5") < 0);
        // Consistent in both directions, so a sort cannot depend on input order.
        Assert.True(NaturalStringComparer.Instance.Compare("e1.5", "e1.05") > 0);
    }

    [Fact]
    public void ShorterStringSortsFirstWhenOneIsAPrefix()
    {
        Assert.True(NaturalStringComparer.Instance.Compare("v1.2", "v1.2.1") < 0);
        Assert.Equal(0, NaturalStringComparer.Instance.Compare("v1.2.3", "v1.2.3"));
    }

    [Fact]
    public void HandlesNullsWithoutThrowing()
    {
        Assert.Equal(0, NaturalStringComparer.Instance.Compare(null, null));
        Assert.True(NaturalStringComparer.Instance.Compare(null, "v1.0") < 0);
        Assert.True(NaturalStringComparer.Instance.Compare("v1.0", null) > 0);
    }

    /// <summary>
    /// The order the SQL backfill produces; a backfilled row and a merged row must agree on it.
    /// </summary>
    [Fact]
    public void MatchesTheOrderTheSqlBackfillProduces()
    {
        // ORDER BY game_version, where the column is COLLATE "natural", over real Bannerlord builds.
        var backfilled = new[] { "v1.0.0", "v1.2.9", "v1.2.10", "v1.2.11", "v1.2.12", "v1.10.0" };

        var shuffled = new[] { "v1.2.12", "v1.10.0", "v1.0.0", "v1.2.10", "v1.2.9", "v1.2.11" };

        Assert.Equal(backfilled, shuffled.Order(NaturalStringComparer.Instance).ToArray());
    }
}