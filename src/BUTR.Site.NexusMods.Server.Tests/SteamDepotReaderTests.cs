using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.SteamWorkshop;

using SteamKit2;
using SteamKit2.CDN;

using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace BUTR.Site.NexusMods.Server.Tests;

// A fake Steam content server that speaks the real formats: a zipped protobuf depot manifest and AES-encrypted, zipped
// chunks checked against their Adler32, so DepotManifest.Deserialize and DepotChunk.Process run for real.
public sealed class SteamDepotReaderTests
{
    private const uint DepotId = 261550;
    private const ulong ManifestId = 1234567890123456789;
    private const ulong RequestCode = 987654321;

    private const string SubModuleXml = """
        <Module>
          <Id value="WorkshopModule" />
          <Name value="Workshop Module" />
          <Version value="v1.0.0" />
          <SingleplayerModule value="true" />
          <MultiplayerModule value="false" />
          <DependedModules />
          <SubModules />
        </Module>
        """;

    internal sealed class FakeDepot
    {
        public readonly byte[] Key = RandomNumberGenerator.GetBytes(32);
        public readonly Dictionary<string, byte[]> Chunks = new(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Requests = new();
        public readonly HashSet<string> DeadHosts = new(StringComparer.OrdinalIgnoreCase);
        public byte[] ManifestZip = Array.Empty<byte>();

        public static FakeDepot Create(bool encryptNames, params (string Name, byte[] Data, int ChunkSize)[] files)
        {
            var depot = new FakeDepot();
            var manifest = new DepotManifest
            {
                DepotID = DepotId,
                ManifestGID = ManifestId,
                CreationTime = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                FilenamesEncrypted = encryptNames,
                Files = new List<DepotManifest.FileData>(),
            };
            foreach (var (name, data, chunkSize) in files)
            {
                var file = new DepotManifest.FileData
                {
                    FileName = encryptNames ? depot.EncryptName(name) : name,
                    FileNameHash = new byte[20],
                    FileHash = SHA1.HashData(data),
                    TotalSize = (ulong) data.Length,
                };
                for (var offset = 0; offset < data.Length; offset += chunkSize)
                {
                    var plain = data.AsSpan(offset, Math.Min(chunkSize, data.Length - offset)).ToArray();
                    var encrypted = depot.EncryptChunk(plain);
                    var id = SHA1.HashData(plain);
                    depot.Chunks[Convert.ToHexString(id)] = encrypted;
                    file.Chunks.Add(new DepotManifest.ChunkData(id, DepotChunk.AdlerHash(plain), (ulong) offset, (uint) encrypted.Length, (uint) plain.Length));
                }
                manifest.Files.Add(file);
            }

            using var serialized = new MemoryStream();
            manifest.Serialize(serialized);
            depot.ManifestZip = Zip(serialized.ToArray());
            return depot;
        }

        private static byte[] Zip(byte[] data)
        {
            using var ms = new MemoryStream();
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            {
                using var entry = zip.CreateEntry("z").Open();
                entry.Write(data, 0, data.Length);
            }
            return ms.ToArray();
        }

        private byte[] Encrypt(byte[] plain)
        {
            using var aes = Aes.Create();
            aes.Key = Key;
            var iv = RandomNumberGenerator.GetBytes(16);
            var encryptedIv = aes.EncryptEcb(iv, PaddingMode.None);
            var body = aes.EncryptCbc(plain, iv, PaddingMode.PKCS7);
            return encryptedIv.Concat(body).ToArray();
        }

        private byte[] EncryptChunk(byte[] plain) => Encrypt(Zip(plain));

        // Steam encrypts the name with a trailing NUL, which DecryptFilenames drops.
        private string EncryptName(string name) => Convert.ToBase64String(Encrypt(Encoding.UTF8.GetBytes(name + "\0")));

        public HttpClient Client() => new(new StubHttpMessageHandler(Respond));

        private HttpResponseMessage Respond(HttpRequestMessage request)
        {
            var uri = request.RequestUri!;
            Requests.Add($"{uri.Host}{uri.AbsolutePath}");
            if (DeadHosts.Contains(uri.Host))
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

            var segments = uri.AbsolutePath.Trim('/').Split('/');
            if (segments is ["depot", var depot, "manifest", var manifest, "5", var code] &&
                depot == DepotId.ToString() && manifest == ManifestId.ToString() && code == RequestCode.ToString())
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(ManifestZip) };
            if (segments is ["depot", var chunkDepot, "chunk", var chunkId] && chunkDepot == DepotId.ToString() && Chunks.TryGetValue(chunkId, out var chunk))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(chunk) };
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        public SteamWorkshopParseRequest Request(params string[] servers) => new()
        {
            Format = ManifestFormat.Bannerlord,
            DepotId = DepotId,
            ManifestId = ManifestId,
            ManifestRequestCode = RequestCode,
            DepotKey = Key,
            Servers = servers.Length > 0 ? servers : new[] { "https://cache1.steamcontent.example/" },
        };
    }

    private static byte[] Blob(int size)
    {
        var data = new byte[size];
        new Random(3).NextBytes(data);
        return data;
    }

    private static Task<ModParseResponse> ReadAsync(FakeDepot depot, SteamWorkshopParseRequest request) =>
        SteamDepotReader.ReadAsync(request, depot.Client(), TimeProvider.System, CancellationToken.None);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ManifestAndChunks_AreDownloadedDecryptedAndParsed(bool encryptNames)
    {
        var depot = FakeDepot.Create(encryptNames,
            ("Modules/WorkshopModule/SubModule.xml", Encoding.UTF8.GetBytes(SubModuleXml), 64),
            ("Modules/WorkshopModule/bin/Win64_Shipping_Client/Big.dll", Blob(4096), 1024));

        var response = await ReadAsync(depot, depot.Request());

        Assert.Equal(SourceParseStatus.Settled, response.Status);
        var manifest = Assert.Single(response.Manifests);
        Assert.Equal("WorkshopModule", manifest.ModuleId);
        Assert.Equal("Workshop Module", manifest.Name);
        Assert.Empty(response.Errors);
        Assert.Equal(1, response.BudgetSpent.Entries);

        // The manifest request carries the code; chunk requests carry nothing but the chunk id, and only the
        // SubModule.xml chunks are fetched.
        Assert.Equal($"cache1.steamcontent.example/depot/{DepotId}/manifest/{ManifestId}/5/{RequestCode}", depot.Requests[0]);
        var chunkRequests = depot.Requests.Skip(1).ToArray();
        Assert.Equal((SubModuleXml.Length + 63) / 64, chunkRequests.Length);
        Assert.All(chunkRequests, x => Assert.Matches($"^cache1\\.steamcontent\\.example/depot/{DepotId}/chunk/[0-9a-f]{{40}}$", x));
    }

    [Fact]
    public async Task DeadServer_FallsBackToTheNext()
    {
        var depot = FakeDepot.Create(false, ("Modules/WorkshopModule/SubModule.xml", Encoding.UTF8.GetBytes(SubModuleXml), 128));
        depot.DeadHosts.Add("dead.steamcontent.example");

        var response = await ReadAsync(depot, depot.Request("https://dead.steamcontent.example/", "https://live.steamcontent.example/"));

        Assert.Equal(SourceParseStatus.Settled, response.Status);
        Assert.Single(response.Manifests);
        Assert.Contains(depot.Requests, x => x.StartsWith("dead.", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EveryServerDead_FailsTheItem()
    {
        var depot = FakeDepot.Create(false, ("Modules/WorkshopModule/SubModule.xml", Encoding.UTF8.GetBytes(SubModuleXml), 128));
        depot.DeadHosts.Add("cache1.steamcontent.example");

        var response = await ReadAsync(depot, depot.Request());

        Assert.Equal(SourceParseStatus.Failed, response.Status);
        Assert.Equal(ParseErrorKind.Transient, response.Failure!.Kind);
        Assert.Contains("503", response.Failure.Message);
    }

    [Fact]
    public async Task WrongDepotKey_FailsTheItem()
    {
        var depot = FakeDepot.Create(false, ("Modules/WorkshopModule/SubModule.xml", Encoding.UTF8.GetBytes(SubModuleXml), 128));
        var request = depot.Request() with { DepotKey = RandomNumberGenerator.GetBytes(32) };

        var response = await ReadAsync(depot, request);

        Assert.Equal(SourceParseStatus.Failed, response.Status);
        Assert.Empty(response.Manifests);
    }

    [Fact]
    public async Task BrokenManifestFile_IsAnEntryError()
    {
        var depot = FakeDepot.Create(false, ("Modules/Broken/SubModule.xml", Encoding.UTF8.GetBytes("<Module><Id value=\"Broken\" /><Version value=\"oops\" /></Module>"), 128));

        var response = await ReadAsync(depot, depot.Request());

        Assert.Equal(SourceParseStatus.Settled, response.Status);
        Assert.Empty(response.Manifests);
        var error = Assert.Single(response.Errors);
        Assert.StartsWith("Failed to parse '", error.Message);
        Assert.NotNull(error.Inner);
    }

    [Theory]
    [InlineData("http://cache1.steamcontent.example/")]
    [InlineData("ftp://cache1.steamcontent.example/")]
    [InlineData("/depot/relative")]
    public async Task NonHttpsServer_IsRejected(string server)
    {
        var depot = FakeDepot.Create(false, ("Modules/WorkshopModule/SubModule.xml", Encoding.UTF8.GetBytes(SubModuleXml), 128));
        var request = depot.Request(server);

        Assert.NotNull(request.Validate());
        await Assert.ThrowsAsync<ArgumentException>(() => ReadAsync(depot, request));
        Assert.Empty(depot.Requests);
    }
}
