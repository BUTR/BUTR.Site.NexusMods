using BUTR.Site.NexusMods.Parsing.ModuleManifests;

namespace BUTR.Site.NexusMods.Server.Tests;

/// <summary>
/// Manifest entries come from uploaded archives, where the declared size does not bound what decompression yields.
/// </summary>
public sealed class LengthLimitedStreamTests
{
    [Fact]
    public void ReadsUpToTheLimit()
    {
        using var stream = new LengthLimitedStream(new MemoryStream(new byte[100]), 100);
        using var copy = new MemoryStream();

        stream.CopyTo(copy);

        Assert.Equal(100, copy.Length);
    }

    [Fact]
    public void ThrowsPastTheLimit()
    {
        using var stream = new LengthLimitedStream(new MemoryStream(new byte[101]), 100);
        using var copy = new MemoryStream();

        Assert.Throws<InvalidDataException>(() => stream.CopyTo(copy));
    }

    [Fact]
    public void BoundsStreamReaderReadToEnd()
    {
        using var stream = new LengthLimitedStream(new MemoryStream(new byte[64 * 1024]), 1024);
        using var reader = new StreamReader(stream);

        Assert.Throws<InvalidDataException>(() => reader.ReadToEnd());
    }
}
