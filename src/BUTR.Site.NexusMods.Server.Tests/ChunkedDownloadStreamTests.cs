using BUTR.Site.NexusMods.Parsing.SteamWorkshop;

namespace BUTR.Site.NexusMods.Server.Tests;

public sealed class ChunkedDownloadStreamTests
{
    private static byte[][] Chunks(params int[] lengths)
    {
        var value = (byte) 0;
        return lengths.Select(length => Enumerable.Range(0, length).Select(_ => value++).ToArray()).ToArray();
    }

    private static ChunkedDownloadStream Open(byte[][] chunks, List<int> downloaded, int? failAt = null) => new(
        chunks.Select(x => x.Length).ToArray(),
        (index, buffer) =>
        {
            if (index == failAt)
                return Task.FromException<int>(new IOException("chunk unavailable"));
            downloaded.Add(index);
            chunks[index].CopyTo(buffer, 0);
            return Task.FromResult(chunks[index].Length);
        });

    [Fact]
    public void Read_ReturnsChunksInOrder()
    {
        var chunks = Chunks(5, 3, 0, 7);
        var downloaded = new List<int>();
        using var stream = Open(chunks, downloaded);

        var result = new MemoryStream();
        stream.CopyTo(result, 4);

        Assert.Equal(chunks.SelectMany(x => x).ToArray(), result.ToArray());
        Assert.Equal(new[] { 0, 1, 2, 3 }, downloaded);
    }

    [Fact]
    public async Task ReadAsync_ReturnsChunksInOrder()
    {
        var chunks = Chunks(5, 3, 7);
        using var stream = Open(chunks, new List<int>());

        var result = new MemoryStream();
        await stream.CopyToAsync(result);

        Assert.Equal(chunks.SelectMany(x => x).ToArray(), result.ToArray());
    }

    [Fact]
    public void Read_DownloadsOnlyTheChunksReached()
    {
        var chunks = Chunks(8, 8, 8);
        var downloaded = new List<int>();
        using var stream = Open(chunks, downloaded);

        var buffer = new byte[6];
        Assert.Equal(6, stream.Read(buffer, 0, 6));

        Assert.Equal(new[] { 0 }, downloaded);
    }

    [Fact]
    public void Read_SurfacesADownloadFailure()
    {
        var chunks = Chunks(4, 4);
        using var stream = Open(chunks, new List<int>(), failAt: 1);

        var buffer = new byte[4];
        Assert.Equal(4, stream.Read(buffer, 0, 4));
        Assert.Throws<IOException>(() => stream.Read(buffer, 0, 4));
    }
}
