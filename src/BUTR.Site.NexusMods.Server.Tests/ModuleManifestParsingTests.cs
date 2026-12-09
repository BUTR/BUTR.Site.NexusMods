using BUTR.Site.NexusMods.Parsing.ModuleManifests;

using System.Text;

namespace BUTR.Site.NexusMods.Server.Tests;

public sealed class ModuleManifestParsingTests
{
    // Non-seekable, like an archive entry stream; counts what the parser pulls from it. The content past the prefix is
    // produced on demand, so a "huge" entry costs nothing to set up.
    private sealed class CountingStream : Stream
    {
        private readonly byte[] _prefix;
        private readonly long _length;
        private long _position;

        public CountingStream(byte[] prefix, long length)
        {
            _prefix = prefix;
            _length = Math.Max(length, prefix.Length);
        }

        public long BytesRead => _position;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _position; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = (int) Math.Min(count, _length - _position);
            for (var i = 0; i < n; i++)
            {
                var at = _position + i;
                buffer[offset + i] = at < _prefix.Length ? _prefix[at] : (byte) 0;
            }
            _position += n;
            return n;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    private static ModuleManifestParseResult Parse(IModuleManifestParser parser, string text) =>
        ModuleManifestParsing.Parse(parser, new MemoryStream(Encoding.UTF8.GetBytes(text)));

    private static byte[] TmodHeader(string name, string version, params (string Name, byte[] Data)[] files)
    {
        using var ms = new MemoryStream();
        using (var writer = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("TMOD"));
            writer.Write("2024.1.0.0");
            writer.Write(new byte[20]);
            writer.Write(new byte[256]);
            writer.Write(0);
            writer.Write(name);
            writer.Write(version);
            writer.Write(files.Length);
            foreach (var (fileName, data) in files)
            {
                writer.Write(fileName);
                writer.Write(data.Length);
                writer.Write(data.Length);
            }
            foreach (var (_, data) in files)
                writer.Write(data);
        }
        return ms.ToArray();
    }

    // BuildProperties: tag, value, ... then an empty-string terminator.
    private static byte[] Info(string displayName)
    {
        using var ms = new MemoryStream();
        using (var writer = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write("displayName");
            writer.Write(displayName);
            writer.Write(string.Empty);
        }
        return ms.ToArray();
    }

    [Fact]
    public void Json_NulEscapes_AreRemovedFromIdNameAndFullManifest()
    {
        var result = Parse(new StardewValleyModuleManifestParser(), """{"UniqueID":"Some\u0000.Mod","Name":"a\u0000b","Version":"1.0.0","Author":"x\u0000"}""");

        var manifest = Assert.Single(result.Manifests);
        Assert.False(result.IsFailure);
        Assert.Equal("Some.Mod", manifest.ModuleId.Value);
        Assert.Equal("ab", manifest.GenericManifest.Name);
        Assert.DoesNotContain(@"\u0000", manifest.FullManifest.RootElement.GetRawText(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("x", manifest.FullManifest.RootElement.GetProperty("Author").GetString());
    }

    [Fact]
    public void Tmod_NulInName_IsRemoved()
    {
        var result = ModuleManifestParsing.Parse(new TerrariaModuleManifestParser(), new MemoryStream(TmodHeader("My\0Mod", "1.0\0.0")));

        var manifest = Assert.Single(result.Manifests);
        Assert.Equal("MyMod", manifest.ModuleId.Value);
        Assert.Equal("1.0.0", manifest.Version.Value);
        Assert.DoesNotContain(@"\u0000", manifest.FullManifest.RootElement.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("\t")]
    public void Bannerlord_BlankModuleId_IsAParseFailure(string id)
    {
        var result = Parse(new BannerlordModuleManifestParser(), $"""
            <Module>
              <Id value="{id}" />
              <Name value="Blank" />
              <Version value="v1.0.0" />
            </Module>
            """);

        Assert.True(result.IsFailure);
        Assert.Empty(result.Manifests);
    }

    [Fact]
    public void BepInEx_BlankGuid_IsDroppedAsAFailure_OtherPluginsKept()
    {
        var result = ModuleManifestParsing.Parse(new BepInExModuleManifestParser(), new MemoryStream(ModuleManifestParserTests.BuildAssembly(("   ", "Blank", "1.0.0"), ("com.good.mod", "Good", "1.0.0"))));

        Assert.Equal("com.good.mod", Assert.Single(result.Manifests).ModuleId.Value);
        Assert.True(result.IsFailure);
        Assert.Contains("blank module id", result.Exception!.Message);
    }

    [Theory]
    [InlineData("  ")]
    [InlineData("\0")]
    public void Tmod_BlankOrNulOnlyName_IsAParseFailure(string name)
    {
        var result = ModuleManifestParsing.Parse(new TerrariaModuleManifestParser(), new MemoryStream(TmodHeader(name, "1.0.0")));

        Assert.True(result.IsFailure);
        Assert.Empty(result.Manifests);
    }

    [Fact]
    public void TextManifest_OverTheLimit_FailsWhileStreaming()
    {
        var oversized = new CountingStream(Encoding.UTF8.GetBytes("<Module>"), ManifestSizeLimits.Text * 4);

        var result = ModuleManifestParsing.Parse(new BannerlordModuleManifestParser(), oversized);

        Assert.True(result.IsFailure);
        Assert.IsType<InvalidDataException>(result.Exception);
        Assert.True(oversized.BytesRead <= ManifestSizeLimits.Text + 64 * 1024);
    }

    [Fact]
    public void LargeTmod_IsParsed_ReadingOnlyItsHead()
    {
        // 2 GB of assets after an Info entry that comes first, as tModLoader writes it.
        var head = TmodHeader("BigMod", "2.0.0", ("Info", Info("Big Mod")));
        var source = new CountingStream(head, 2L * 1024 * 1024 * 1024);

        var result = ModuleManifestParsing.Parse(new TerrariaModuleManifestParser(), source);

        var manifest = Assert.Single(result.Manifests);
        Assert.False(result.IsFailure);
        Assert.Equal("BigMod", manifest.ModuleId.Value);
        Assert.Equal("Big Mod", manifest.GenericManifest.Name);
        Assert.True(source.BytesRead < 64 * 1024, $"read {source.BytesRead} bytes");
    }

    [Fact]
    public void TmodWithInfoBehindHugeAsset_StopsAtTheReadBudget()
    {
        var asset = new byte[TerrariaModuleManifestParser.MaxBytesRead * 2];
        var source = new CountingStream(TmodHeader("LateInfo", "1.0.0", ("Content/huge.rawimg", asset), ("Info", Info("Late"))), long.MaxValue / 2);

        var result = ModuleManifestParsing.Parse(new TerrariaModuleManifestParser(), source);

        var manifest = Assert.Single(result.Manifests);
        Assert.Equal("LateInfo", manifest.ModuleId.Value);
        Assert.Equal("LateInfo", manifest.GenericManifest.Name); // Info was not reached; the header still identifies the mod
        Assert.True(source.BytesRead <= TerrariaModuleManifestParser.MaxBytesRead + 64 * 1024, $"read {source.BytesRead} bytes");
    }

    [Fact]
    public void LegacyTmod_IsReadWithinTheBudget()
    {
        using var ms = new MemoryStream();
        using (var writer = new BinaryWriter(ms, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("TMOD"));
            writer.Write("0.10.1.5");
            writer.Write(new byte[20]);
            writer.Write(new byte[256]);
            writer.Write(0);
        }
        using (var deflate = new System.IO.Compression.DeflateStream(ms, System.IO.Compression.CompressionMode.Compress, leaveOpen: true))
        using (var writer = new BinaryWriter(deflate, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write("LegacyMod");
            writer.Write("0.5.0");
        }
        var source = new CountingStream(ms.ToArray(), 512L * 1024 * 1024);

        var result = ModuleManifestParsing.Parse(new TerrariaModuleManifestParser(), source);

        Assert.Equal("LegacyMod", Assert.Single(result.Manifests).ModuleId.Value);
        Assert.True(source.BytesRead < 64 * 1024, $"read {source.BytesRead} bytes");
    }

    [Fact]
    public void BufferedParser_GetsTheEntryInMemory_UpToItsCap()
    {
        var oversized = new CountingStream(Encoding.ASCII.GetBytes("MZ"), ManifestSizeLimits.Assembly + 1);

        var result = ModuleManifestParsing.Parse(new BepInExModuleManifestParser(), oversized);

        Assert.True(result.IsFailure);
        Assert.IsType<InvalidDataException>(result.Exception);
    }
}
