using BUTR.Site.NexusMods.Parsing.ModuleManifests;

using System.Linq;
using System.Text;
using System.Xml;

namespace BUTR.Site.NexusMods.Server.Tests;

public sealed class ManifestHardeningTests
{
    private static ModuleManifestParseResult Parse(IModuleManifestParser parser, string text) =>
        ModuleManifestParsing.Parse(parser, new MemoryStream(Encoding.UTF8.GetBytes(text)));

    private static string Nested(int depth) => string.Concat(Enumerable.Repeat("<a>", depth)) + "x" + string.Concat(Enumerable.Repeat("</a>", depth));

    // Forward-only, like an archive entry stream.
    private sealed class ForwardOnlyStream : Stream
    {
        private readonly Stream _inner;
        public ForwardOnlyStream(byte[] data) => _inner = new MemoryStream(data);
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private sealed class CapturingParser : IModuleManifestParser
    {
        public long ReceivedLength = -1;
        public byte[]? Buffer;
        public bool IsManifestFile(string filePathOrName) => true;
        public ManifestEntryLimits EntryLimits { get; } = ManifestEntryLimits.Buffered(1024);

        public ModuleManifestParseResult Parse(Stream stream)
        {
            ReceivedLength = stream.Length;
            if (stream is MemoryStream memory && memory.TryGetBuffer(out var segment))
                Buffer = segment.Array;
            return ModuleManifestParseResult.NotAManifest;
        }
    }

    private sealed class ManualClock : TimeProvider
    {
        public long Ticks;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Ticks;
    }

    // The innermost text node sits one level below its element.
    [Fact]
    public void Xml_NestedToTheLimit_Loads()
    {
        var document = ManifestXml.Load(Nested(ManifestXml.MaxDepth));

        Assert.Equal("x", document.DocumentElement!.InnerText);
    }

    [Fact]
    public void Xml_NestedPastTheLimit_IsRejected()
    {
        Assert.Throws<XmlException>(() => ManifestXml.Load(Nested(ManifestXml.MaxDepth + 1)));
    }

    [Fact]
    public void Xml_Dtd_IsRejected()
    {
        Assert.Throws<XmlException>(() => ManifestXml.Load("""<?xml version="1.0"?><!DOCTYPE Module [<!ENTITY x "y">]><Module>&x;</Module>"""));
    }

    [Fact]
    public void Rimworld_AboutNestedFarPastTheLimit_IsAFailedManifest()
    {
        var xml = "<ModMetaData><packageId>lt.deep</packageId><name>Deep</name><extra>" + Nested(100_000) + "</extra></ModMetaData>";

        var result = Parse(new RimworldModuleManifestParser(), xml);

        Assert.True(result.IsFailure);
        Assert.IsType<XmlException>(result.Exception);
        Assert.Empty(result.Manifests);
    }

    [Fact]
    public void Rimworld_DoctypeWithEntityBomb_IsAFailedManifest()
    {
        var entities = "<!ENTITY lol0 \"lol\">" + string.Concat(Enumerable.Range(1, 9).Select(i => $"<!ENTITY lol{i} \"{string.Concat(Enumerable.Repeat($"&lol{i - 1};", 10))}\">"));
        var xml = $"<?xml version=\"1.0\"?><!DOCTYPE ModMetaData [{entities}]><ModMetaData><packageId>lt.bomb</packageId><name>Bomb</name><description>&lol9;</description></ModMetaData>";

        var result = Parse(new RimworldModuleManifestParser(), xml);

        Assert.True(result.IsFailure);
        Assert.Empty(result.Manifests);
    }

    [Fact]
    public void Bannerlord_DoctypeWithEntityBomb_IsAFailedManifest()
    {
        var entities = "<!ENTITY lol0 \"lol\">" + string.Concat(Enumerable.Range(1, 9).Select(i => $"<!ENTITY lol{i} \"{string.Concat(Enumerable.Repeat($"&lol{i - 1};", 10))}\">"));
        var xml = $"<?xml version=\"1.0\"?><!DOCTYPE Module [{entities}]><Module><Id value=\"Bomb\" /><Name value=\"&lol9;\" /><Version value=\"v1.0.0\" /></Module>";

        var result = Parse(new BannerlordModuleManifestParser(), xml);

        Assert.True(result.IsFailure);
        Assert.Contains("DTD", result.Exception!.Message);
    }

    [Fact]
    public void Buffered_DeclaredSize_IsTheOnlyCopy()
    {
        var parser = new CapturingParser();

        var result = ModuleManifestParsing.Parse(parser, new ForwardOnlyStream(new byte[300]), declaredSize: 300);

        Assert.False(result.IsFailure);
        Assert.Equal(300, parser.Buffer!.Length);
        Assert.Equal(300, parser.ReceivedLength);
    }

    [Fact]
    public void Buffered_UnknownSize_IsHandedOverWithoutAnotherCopy()
    {
        var parser = new CapturingParser();

        var result = ModuleManifestParsing.Parse(parser, new ForwardOnlyStream(new byte[300]));

        Assert.False(result.IsFailure);
        Assert.NotNull(parser.Buffer);
        Assert.Equal(300, parser.ReceivedLength);
    }

    [Theory]
    [InlineData(299)]
    [InlineData(301)]
    public void Buffered_DeclaredSizeThatDoesNotMatch_IsAFailure(long declared)
    {
        var result = ModuleManifestParsing.Parse(new CapturingParser(), new ForwardOnlyStream(new byte[300]), declared);

        Assert.True(result.IsFailure);
    }

    [Fact]
    public void BepInEx_ReadsTheBufferedEntryInPlace()
    {
        var assembly = ModuleManifestParserTests.BuildAssembly(("com.inplace.mod", "InPlace", "1.2.3"));

        var result = ModuleManifestParsing.Parse(new BepInExModuleManifestParser(), new ForwardOnlyStream(assembly), assembly.Length);

        Assert.Equal("com.inplace.mod", Assert.Single(result.Manifests).ModuleId.Value);
    }

    [Fact]
    public void Budget_CountsEntries()
    {
        var budget = new ManifestParseBudget(TimeProvider.System, maxEntries: 2);
        budget.Open(() => new MemoryStream()).Dispose();
        budget.Open(() => new MemoryStream()).Dispose();

        Assert.Throws<ManifestParseBudgetExceededException>(() => budget.Open(() => new MemoryStream()));
    }

    [Fact]
    public void Budget_CountsBytesAcrossEntries()
    {
        var budget = new ManifestParseBudget(TimeProvider.System, maxBytes: 1000);
        using (var first = budget.Open(() => new MemoryStream(new byte[600])))
            first.CopyTo(Stream.Null);

        using var second = budget.Open(() => new MemoryStream(new byte[600]));
        Assert.Throws<ManifestParseBudgetExceededException>(() => second.CopyTo(Stream.Null));
    }

    [Fact]
    public void Budget_StopsAReadPastTheParseTime_AndCarriesTheTimeOver()
    {
        var clock = new ManualClock();
        var budget = new ManifestParseBudget(clock, maxParseTime: TimeSpan.FromSeconds(10));
        var buffer = new byte[16];

        using (var first = budget.Open(() => new MemoryStream(new byte[64])))
        {
            Assert.Equal(16, first.Read(buffer, 0, 16));
            clock.Ticks += TimeSpan.FromSeconds(6).Ticks;
            Assert.Equal(16, first.Read(buffer, 0, 16));
        }

        using var second = budget.Open(() => new MemoryStream(new byte[64]));
        clock.Ticks += TimeSpan.FromSeconds(5).Ticks;
        Assert.Throws<ManifestParseBudgetExceededException>(() => second.Read(buffer, 0, 16));
    }
}
