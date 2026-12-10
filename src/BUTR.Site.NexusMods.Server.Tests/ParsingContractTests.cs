using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Parsing.Contracts;
using BUTR.Site.NexusMods.Parsing.ModuleManifests;

using System.Net;
using System.Text.Json;

namespace BUTR.Site.NexusMods.Server.Tests;

// The server and the parsing service only share this wire format; the server reads the answers as untrusted.
public sealed class ParsingContractTests
{
    private static T RoundTrip<T>(T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo) =>
        JsonSerializer.Deserialize(JsonSerializer.Serialize(value, typeInfo), typeInfo)!;

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static ParsedManifestModel Model(string moduleId = "Mod", string version = "v1.0.0", string json = """{"Id":"Mod"}""") => new()
    {
        ModuleId = moduleId,
        Version = version,
        Name = "My Mod",
        Url = "https://example.com",
        IsOfficial = false,
        IsSingleplayer = true,
        IsMultiplayer = false,
        Manifest = Json(json),
    };

    [Fact]
    public void NexusModsRequest_RoundTrips_WithEnumsAsStrings()
    {
        var request = new NexusModsParseRequest
        {
            Format = ManifestFormat.StardewValley,
            Source = NexusModsSource.Original,
            Urls = new[] { "https://cf-files.nexusmods.com/a.zip?sig=x" },
            BudgetSpent = new ParseBudgetUsage(3, 4096, 1500),
        };

        var json = JsonSerializer.Serialize(request, ParsingJsonContext.Default.NexusModsParseRequest);
        var copy = RoundTrip(request, ParsingJsonContext.Default.NexusModsParseRequest);

        Assert.Contains("\"format\":\"StardewValley\"", json);
        Assert.Contains("\"source\":\"Original\"", json);
        Assert.Equal(request.Format, copy.Format);
        Assert.Equal(request.Urls, copy.Urls);
        Assert.Equal(request.BudgetSpent, copy.BudgetSpent);
        Assert.Null(copy.Validate());
    }

    [Fact]
    public void SteamRequest_RoundTrips_KeyAsBase64_IdsExact()
    {
        var key = Enumerable.Range(0, 32).Select(x => (byte) x).ToArray();
        var request = new SteamWorkshopParseRequest
        {
            Format = ManifestFormat.Terraria,
            DepotId = 1281930,
            ManifestId = ulong.MaxValue - 1,
            ManifestRequestCode = 12345678901234567890,
            DepotKey = key,
            Servers = new[] { "https://cache1.steamcontent.com/" },
        };

        var json = JsonSerializer.Serialize(request, ParsingJsonContext.Default.SteamWorkshopParseRequest);
        var copy = RoundTrip(request, ParsingJsonContext.Default.SteamWorkshopParseRequest);

        Assert.Contains(Convert.ToBase64String(key), json);
        Assert.Equal(request.ManifestId, copy.ManifestId);
        Assert.Equal(request.ManifestRequestCode, copy.ManifestRequestCode);
        Assert.Equal(key, copy.DepotKey);
        Assert.Null(copy.Validate());
    }

    [Fact]
    public void Response_RoundTrips_ManifestJsonAndErrorChains()
    {
        var response = ModParseResponse.Settled(
            new[] { Model(json: """{"Id":"Mod","Nested":{"List":[1,"two",null]}}""") },
            new[] { ParseErrors.From(new InvalidOperationException("Failed to parse 'a/SubModule.xml'", new FormatException("bad version"))) })
            with
        { FileName = "Mod-1-0.zip", BudgetSpent = new ParseBudgetUsage(2, 100, 5) };

        var copy = RoundTrip(response, ParsingJsonContext.Default.ModParseResponse);

        Assert.Equal(SourceParseStatus.Settled, copy.Status);
        Assert.Equal(response.Manifests[0].Manifest.GetRawText(), copy.Manifests[0].Manifest.GetRawText());
        var error = ParseErrors.ToException(Assert.Single(copy.Errors));
        Assert.Equal("Failed to parse 'a/SubModule.xml'", error.Message);
        Assert.Equal("bad version", error.InnerException!.Message);
        Assert.Contains("System.FormatException: bad version", error.ToString());
        Assert.Equal(response.BudgetSpent, copy.BudgetSpent);
        Assert.Equal("Mod-1-0.zip", copy.FileName);
    }

    [Fact]
    public void Errors_KeepTheirKind()
    {
        var budget = ParseErrors.ToException(ParseErrors.From(new ManifestParseBudgetExceededException("too many")));
        var transient = ParseErrors.ToException(ParseErrors.From(new InvalidOperationException("outer", new HttpRequestException("reset", null, HttpStatusCode.BadGateway))));
        var plain = ParseErrors.ToException(ParseErrors.From(new InvalidDataException("corrupt")));

        Assert.IsType<ManifestParseBudgetExceededException>(budget);
        Assert.Equal("too many", budget.Message);
        Assert.True(ParseErrors.IsTransient(transient));
        Assert.False(ParseErrors.IsTransient(plain));
    }

    [Fact]
    public void Errors_FromTheWire_AreCapped()
    {
        ParseErrorModel? chain = null;
        for (var i = 0; i < 50; i++)
            chain = new ParseErrorModel { Kind = ParseErrorKind.Error, Type = "T", Message = new string('x', 100_000), Inner = chain };

        var exception = ParseErrors.ToException(chain!);

        var depth = 0;
        for (var e = exception; e is not null; e = e.InnerException)
        {
            depth++;
            Assert.True(e.Message.Length <= ParseErrors.MaxMessageLength);
        }
        Assert.Equal(ParseErrors.MaxDepth, depth);
    }

    [Theory]
    [InlineData("", "v1.0.0")]
    [InlineData("   ", "v1.0.0")]
    [InlineData("Mod\0", "v1.0.0")]
    [InlineData("Mod", "v1.0.0\0")]
    public void Read_RejectsMalformedIdsAndVersions(string moduleId, string version)
    {
        var (manifests, exceptions) = ModParseResults.Read(ModParseResponse.Settled(new[] { Model(moduleId, version) }, Array.Empty<ParseErrorModel>()));

        Assert.Empty(manifests);
        Assert.Contains("invalid manifest", Assert.Single(exceptions).Message);
    }

    [Fact]
    public void Read_RejectsOverlongIds_NulInJson_AndNonObjects_KeepsTheRest()
    {
        var response = ModParseResponse.Settled(new[]
        {
            Model(new string('a', 300)),
            Model(json: """{"Id":"a\u0000b"}"""),
            Model(json: "[1,2]"),
            Model("Good"),
        }, Array.Empty<ParseErrorModel>());

        var (manifests, exceptions) = ModParseResults.Read(response);

        Assert.Equal("Good", Assert.Single(manifests).ModuleId.Value);
        Assert.Equal(3, exceptions.Count);
    }

    [Fact]
    public void Read_ValidManifest_BecomesTheStoredShape()
    {
        var (manifests, exceptions) = ModParseResults.Read(ModParseResponse.Settled(new[] { Model() }, Array.Empty<ParseErrorModel>()));

        Assert.Empty(exceptions);
        var manifest = Assert.Single(manifests);
        Assert.Equal("Mod", manifest.GenericManifest.ModuleId.Value);
        Assert.Equal("v1.0.0", manifest.GenericManifest.Version.Value);
        Assert.Equal("My Mod", manifest.GenericManifest.Name);
        Assert.Empty(manifest.GenericManifest.AdditionalData);
        Assert.Equal("Mod", manifest.FullManifest.RootElement.GetProperty("Id").GetString());
    }

    [Fact]
    public void BudgetSpent_NeverGoesBackwards()
    {
        var before = new ParseBudgetUsage(10, 1000, 500);
        var response = ModParseResponse.Unreadable("x") with { BudgetSpent = new ParseBudgetUsage(2, 5000, 0) };

        Assert.Equal(new ParseBudgetUsage(10, 5000, 500), ModParseResults.BudgetSpent(response, before));
    }

    [Fact]
    public void ManifestFormats_CoverEveryTenant()
    {
        foreach (var tenant in BUTR.Site.NexusMods.Domain.Primitives.TenantId.Values)
            Assert.NotNull(ManifestFormats.FromTenant(tenant));
        Assert.Null(ManifestFormats.FromTenant(BUTR.Site.NexusMods.Domain.Primitives.TenantId.None));
    }
}