using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests;

public sealed class NexusModsApiV3ClientTests
{
    private static readonly NexusModsApiKey ApiKey = NexusModsApiKey.From("test-key");

    private static NexusModsApiV3Client CreateClient(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var httpClient = new HttpClient(new StubHttpMessageHandler(respond)) { BaseAddress = new Uri("https://api.nexusmods.com/v3/") };
        return new NexusModsApiV3Client(httpClient);
    }

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task GetRepackedDownloadLinkAsync_PostsToDownloadRepacked_AndParsesLink()
    {
        HttpRequestMessage? captured = null;
        var client = CreateClient(request =>
        {
            captured = request;
            return Json("""{"download_url":"https://repacked-files.nexusmods.com/abc?exp=1&kid=k&name=f.zip&sig=s","expires_at":"2026-08-25T16:00:00Z"}""");
        });

        var fetch = await client.GetRepackedDownloadLinkAsync(NexusModsModFileVersionId.From(14316263985778), ApiKey, CancellationToken.None);

        var result = fetch.Value;
        Assert.NotNull(result);
        Assert.Equal("https://repacked-files.nexusmods.com/abc?exp=1&kid=k&name=f.zip&sig=s", result.Url);
        Assert.Equal(new DateTimeOffset(2026, 8, 25, 16, 0, 0, TimeSpan.Zero), result.ExpiresAt);

        Assert.NotNull(captured);
        Assert.Equal(HttpMethod.Post, captured.Method);
        Assert.Equal("https://api.nexusmods.com/v3/mod-file-versions/14316263985778/download-repacked", captured.RequestUri!.ToString());
        Assert.Equal("test-key", captured.Headers.GetValues("apikey").Single());
        Assert.Equal("BUTR.Site.NexusMods", captured.Headers.GetValues("Application-Name").Single());
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, false)]
    [InlineData(HttpStatusCode.Forbidden, false)]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    public async Task GetRepackedDownloadLinkAsync_NonSuccess_IsClassified(HttpStatusCode status, bool transient)
    {
        var client = CreateClient(_ => new HttpResponseMessage(status));

        var result = await client.GetRepackedDownloadLinkAsync(NexusModsModFileVersionId.From(1), ApiKey, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(transient, result.IsTransientFailure);
    }

    [Fact]
    public async Task GetRepackedDownloadLinkAsync_NetworkError_IsTransient()
    {
        var client = CreateClient(_ => throw new HttpRequestException("connection reset"));

        var result = await client.GetRepackedDownloadLinkAsync(NexusModsModFileVersionId.From(1), ApiKey, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.True(result.IsTransientFailure);
    }

    [Fact]
    public async Task GetModFilesAsync_UsesCompositeModUid_AndParsesAggregates()
    {
        HttpRequestMessage? captured = null;
        var client = CreateClient(request =>
        {
            captured = request;
            // Shape observed live for Bannerlord mod 612 (Mod Configuration Menu).
            return Json("""{"data":{"mod_files":[{"id":"1731514","name":"Mod Configuration Menu","is_active":true,"last_file_uploaded_at":"2026-08-23T20:15:32.000+00:00","versions_count":171,"archived_count":2,"removed_count":17},{"id":"999","name":"Legacy","is_active":false,"last_file_uploaded_at":null,"versions_count":0,"archived_count":0,"removed_count":0}]}}""");
        });

        var result = await client.GetModFilesAsync(3174, NexusModsModId.From(612), ApiKey, CancellationToken.None);

        Assert.NotNull(captured);
        Assert.Equal(HttpMethod.Get, captured.Method);
        Assert.Equal("https://api.nexusmods.com/v3/mods/13632226198116/files", captured.RequestUri!.ToString()); // (3174 << 32) | 612

        Assert.NotNull(result);
        Assert.Equal(2, result.Count);
        Assert.Equal(new NexusModsModFile("1731514", "Mod Configuration Menu", true, new DateTimeOffset(2026, 8, 23, 20, 15, 32, TimeSpan.Zero), 171), result[0]);
        Assert.False(result[1].IsActive);
        Assert.Null(result[1].LastFileUploadedAt);
    }

    [Fact]
    public async Task GetModFileVersionsAsync_ParsesIdsCategoriesAndTimestamps()
    {
        HttpRequestMessage? captured = null;
        var client = CreateClient(request =>
        {
            captured = request;
            return Json("""
                {"data":{"versions":[
                  {"id":"13632226263577","file":{"id":"1731514","name":"Mod Configuration Menu"},"position":"171","game_scoped_id":"66073","name":"Mod Configuration Menu","version":"5.12.3","category":"main","uploaded_at":"2026-08-23T20:15:32.000+00:00","is_primary":true},
                  {"id":"13632226260962","file":{"id":"1731514","name":"Mod Configuration Menu"},"position":"170","game_scoped_id":"63458","name":"Mod Configuration Menu","version":"5.12.2","category":"old_version","uploaded_at":"2026-07-21T21:19:36.000+00:00"},
                  {"id":"13632226200000","file":{"id":"1731514","name":"Mod Configuration Menu"},"position":"1","game_scoped_id":"2001","name":"Mod Configuration Menu","version":"1.0","category":"removed","uploaded_at":"2020-01-01T00:00:00.000+00:00"},
                  {"id":"not-a-number","file":{"id":"1731514","name":"x"},"position":"0","game_scoped_id":"1","name":"x","version":"0","category":"main","uploaded_at":"2020-01-01T00:00:00.000+00:00"}
                ]}}
                """);
        });

        var result = await client.GetModFileVersionsAsync("1731514", ApiKey, CancellationToken.None);

        Assert.NotNull(captured);
        Assert.Equal("https://api.nexusmods.com/v3/mod-files/1731514/versions", captured.RequestUri!.ToString());

        Assert.NotNull(result);
        Assert.Equal(3, result.Count); // the unparseable id is dropped, not guessed

        var main = result[0];
        Assert.Equal(NexusModsModFileVersionId.From(13632226263577), main.VersionId);
        Assert.Equal(NexusModsFileId.From(66073), main.FileId);
        Assert.Equal("5.12.3", main.Version);
        Assert.Equal(NexusModsModFileCategory.Main, main.Category);
        Assert.True(main.IsPrimary);
        Assert.True(main.IsActive);
        Assert.Equal(new DateTimeOffset(2026, 8, 23, 20, 15, 32, TimeSpan.Zero), main.UploadedAt);
        Assert.Null(main.FileName);

        Assert.Equal(NexusModsModFileCategory.OldVersion, result[1].Category);
        Assert.True(result[1].IsActive);
        Assert.False(result[1].IsPrimary);

        Assert.Equal(NexusModsModFileCategory.Removed, result[2].Category);
        Assert.False(result[2].IsActive);
    }

    [Fact]
    public async Task GetModFilesAsync_Forbidden_ReturnsNull()
    {
        var client = CreateClient(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        Assert.Null(await client.GetModFilesAsync(3174, NexusModsModId.From(1), ApiKey, CancellationToken.None));
        Assert.Null(await client.GetModFileVersionsAsync("1", ApiKey, CancellationToken.None));
    }
}