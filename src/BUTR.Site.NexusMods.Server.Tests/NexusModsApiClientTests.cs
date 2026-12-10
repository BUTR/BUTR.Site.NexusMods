using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using Xunit;

namespace BUTR.Site.NexusMods.Server.Tests;

// The v1 client deserializes through a source-generated JsonSerializerContext. Vogen id converters resolve their
// underlying primitive from that context at runtime, so every payload with a Vogen-typed field must round-trip here;
// a missing [JsonSerializable(typeof(int))] otherwise only shows up as a runtime NotSupportedException.
public sealed class NexusModsApiClientTests
{
    private static readonly NexusModsApiKey ApiKey = NexusModsApiKey.From("test-key");
    private static readonly NexusModsGameDomain GameDomain = NexusModsGameDomain.From("mountandblade2bannerlord");

    private static NexusModsApiClient CreateClient(Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        var httpClient = new HttpClient(new StubHttpMessageHandler(respond)) { BaseAddress = new Uri("https://api.nexusmods.com/") };
        var cache = new MemoryDistributedCache(Microsoft.Extensions.Options.Options.Create(new MemoryDistributedCacheOptions()));
        return new NexusModsApiClient(httpClient, cache);
    }

    private static HttpResponseMessage Json(string body)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        // The client reads the v1 rate-limit headers after every call.
        response.Headers.Add("X-RL-Daily-Remaining", "2400");
        response.Headers.Add("X-RL-Hourly-Limit", "100");
        response.Headers.Add("X-RL-Hourly-Remaining", "100");
        response.Headers.Add("X-RL-Hourly-Reset", DateTime.UtcNow.AddHours(1).ToString("O"));
        return response;
    }

    [Fact]
    public async Task GetAllModUpdatesAsync_DeserializesVogenModIds()
    {
        var client = CreateClient(_ => Json("""[{"mod_id":612,"latest_file_update":1787689532,"latest_mod_activity":1787689600},{"mod_id":2593,"latest_file_update":1787000000,"latest_mod_activity":1787000001}]"""));

        var result = await client.GetAllModUpdatesAsync(GameDomain, NexusModsModUpdatePeriod.Week, ApiKey, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(2, result.Length);
        Assert.Equal(NexusModsModId.From(612), result[0].Id);
        Assert.Equal(1787689532, result[0].LatestFileUpdateTimestamp);
        Assert.Equal(NexusModsModId.From(2593), result[1].Id);
    }

    [Fact]
    public async Task GetModAsync_DeserializesVogenModAndUserIds()
    {
        var client = CreateClient(_ => Json("""
            {"name":"Mod Configuration Menu","picture_url":"https://x/y.png","mod_id":612,"version":"5.12.3","created_timestamp":1590000000,"updated_timestamp":1787689532,
             "author":"Aragas","uploaded_by":"Aragas","status":"published","available":true,"user":{"member_id":6873508,"name":"Aragas"}}
            """));

        var result = await client.GetModAsync(GameDomain, NexusModsModId.From(612), ApiKey, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(NexusModsModId.From(612), result.Id);
        Assert.Equal(NexusModsUserId.From(6873508), result.User.Id);
        Assert.Equal("Aragas", result.User.Name);
        Assert.Equal(1590000000, result.CreatedTimestamp);
    }

    [Fact]
    public async Task GetModFileLinksAsync_ReadsEveryMirror()
    {
        var client = CreateClient(_ => Json("""
            [{"name":"Nexus CDN","short_name":"Nexus CDN","URI":"https://cf-files.nexusmods.com/cdn/3174/66073/Mod-3174-1-0.zip?md5=a"},
             {"name":"Amsterdam","short_name":"AMS","URI":"https://supporter-files.nexus-cdn.com/3174/66073/Mod-3174-1-0.zip?md5=b"}]
            """));

        var fetch = await client.GetModFileLinksAsync(GameDomain, NexusModsModId.From(3174), NexusModsFileId.From(66073), ApiKey, CancellationToken.None);

        var result = fetch.Value;
        Assert.NotNull(result);
        Assert.Equal(2, result.Length);
        Assert.StartsWith("https://cf-files.nexusmods.com/", result[0].Url);
        Assert.StartsWith("https://supporter-files.nexus-cdn.com/", result[1].Url);
    }

    [Fact]
    public async Task ValidateAPIKeyAsync_DeserializesVogenUserFields()
    {
        var client = CreateClient(_ => Json("""{"user_id":6873508,"key":"test-key","name":"Aragas","email":"a@example.com","profile_url":"https://x","is_supporter":true,"is_premium":true}"""));

        var result = await client.ValidateAPIKeyAsync(ApiKey, CancellationToken.None);

        Assert.True(result.IsValid);
        Assert.Equal(NexusModsUserId.From(6873508), result.Value!.UserId);
    }

    private const string ModJson = """
        {"name":"Mod","picture_url":"https://x/y.png","mod_id":612,"version":"1.0","created_timestamp":1590000000,"updated_timestamp":1787689532,
         "author":"A","uploaded_by":"A","status":"published","available":true,"user":{"member_id":6873508,"name":"A"}}
        """;

    // The rate-limit headers only pace later calls; however they look, the response in hand is kept.
    [Theory]
    [InlineData(null, null, null, null)]                     // no rate-limit headers at all
    [InlineData("0", "0", "0", "past")]                      // daily and hourly spent, reset already passed
    [InlineData("0", "garbage", "-5", "not a date")]         // unparseable and negative values
    [InlineData("0", "100", "0", "future")]                  // hourly spent until a future reset
    public async Task GetModAsync_KeepsTheResponse_WhateverTheRateLimitHeaders(string? daily, string? hourlyLimit, string? hourlyRemaining, string? reset)
    {
        var client = CreateClient(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(ModJson, Encoding.UTF8, "application/json") };
            if (daily is not null) response.Headers.Add("X-RL-Daily-Remaining", daily);
            if (hourlyLimit is not null) response.Headers.Add("X-RL-Hourly-Limit", hourlyLimit);
            if (hourlyRemaining is not null) response.Headers.Add("X-RL-Hourly-Remaining", hourlyRemaining);
            if (reset is not null)
            {
                response.Headers.TryAddWithoutValidation("X-RL-Hourly-Reset", reset switch
                {
                    "past" => DateTimeOffset.UtcNow.AddHours(-1).ToString("O"),
                    "future" => DateTimeOffset.UtcNow.AddHours(1).ToString("O"),
                    _ => reset,
                });
            }
            return response;
        });

        var result = await client.GetModAsync(GameDomain, NexusModsModId.From(612), ApiKey, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(NexusModsModId.From(612), result.Id);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, false)]
    [InlineData(HttpStatusCode.NotFound, false)]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    [InlineData(HttpStatusCode.BadGateway, true)]
    public async Task GetModFileLinksAsync_Failure_IsClassified(HttpStatusCode status, bool transient)
    {
        var client = CreateClient(_ => new HttpResponseMessage(status));

        var result = await client.GetModFileLinksAsync(GameDomain, NexusModsModId.From(3174), NexusModsFileId.From(66073), ApiKey, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(transient, result.IsTransientFailure);
    }

    // A caller cancelled while queued on the per-key lock must not release a lock it never acquired: that would let the
    // next caller run alongside the one holding it.
    [Fact]
    public async Task GetAllModUpdatesAsync_CancelledWhileQueued_DoesNotReleaseTheLock()
    {
        using var gate = new ManualResetEventSlim(false);
        var inside = 0;
        var maxInside = 0;
        var client = CreateClient(_ =>
        {
            var now = Interlocked.Increment(ref inside);
            InterlockedMax(ref maxInside, now);
            gate.Wait(TimeSpan.FromSeconds(10));
            Interlocked.Decrement(ref inside);
            return Json("[]");
        });

        var holder = Task.Run(() => client.GetAllModUpdatesAsync(GameDomain, NexusModsModUpdatePeriod.Week, ApiKey, CancellationToken.None));
        await WaitUntilAsync(() => Volatile.Read(ref inside) == 1);

        using (var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(100)))
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetAllModUpdatesAsync(GameDomain, NexusModsModUpdatePeriod.Week, ApiKey, cts.Token));

        var next = Task.Run(() => client.GetAllModUpdatesAsync(GameDomain, NexusModsModUpdatePeriod.Week, ApiKey, CancellationToken.None));
        await Task.Delay(300);
        gate.Set();
        await Task.WhenAll(holder, next);

        Assert.Equal(1, maxInside);
    }

    private static void InterlockedMax(ref int target, int value)
    {
        int current;
        while (value > (current = Volatile.Read(ref target)) && Interlocked.CompareExchange(ref target, value, current) != current) { }
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (!condition() && DateTime.UtcNow < deadline)
            await Task.Delay(10);
        Assert.True(condition());
    }
}
