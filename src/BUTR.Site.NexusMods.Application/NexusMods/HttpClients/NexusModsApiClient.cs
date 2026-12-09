using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.NexusMods.Services;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

using ComposableAsync;

using Microsoft.Extensions.Caching.Distributed;

using RateLimiter;

using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.NexusMods.HttpClients;

internal sealed partial class NexusModsApiClient : INexusModsApiClient
{
    private sealed record ValidateResponse(
        [property: JsonPropertyName("user_id")] NexusModsUserId UserId,
        [property: JsonPropertyName("key")] NexusModsApiKey Key,
        [property: JsonPropertyName("name")] NexusModsUserName Name,
        [property: JsonPropertyName("email")] NexusModsUserEMail EMail,
        [property: JsonPropertyName("profile_url")] string ProfileUrl,
        [property: JsonPropertyName("is_supporter")] bool IsSupporter,
        [property: JsonPropertyName("is_premium")] bool IsPremium
    );

    private sealed record UpdatedModsResponse(
        [property: JsonPropertyName("mod_id")] NexusModsModId Id,
        [property: JsonPropertyName("latest_file_update")] long LatestFileUpdateTimestamp,
        [property: JsonPropertyName("latest_mod_activity")] long LatestModActivityTimestamp
    );

    private sealed record ModInfoResponse(
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("picture_url")] string PictureUrl,
        [property: JsonPropertyName("mod_id")] NexusModsModId Id,
        [property: JsonPropertyName("version")] string Version,
        [property: JsonPropertyName("created_timestamp")] long CreatedTimestamp,
        [property: JsonPropertyName("updated_timestamp")] long UpdatedTimestamp,
        [property: JsonPropertyName("author")] string Author,
        [property: JsonPropertyName("uploaded_by")] string UploadedBy,
        [property: JsonPropertyName("status")] string Status,
        [property: JsonPropertyName("available")] bool Available,
        [property: JsonPropertyName("user")] ModInfoResponse.UserModel User
    )
    {
        public sealed record UserModel(
            [property: JsonPropertyName("member_id")] NexusModsUserId Id,
            [property: JsonPropertyName("name")] string Name
        );
    }

    private sealed record DownloadLinkResponse(
        [property: JsonPropertyName("URI")] string Url
    );

    [JsonSerializable(typeof(ValidateResponse))]
    [JsonSerializable(typeof(UpdatedModsResponse[]))]
    [JsonSerializable(typeof(ModInfoResponse))]
    [JsonSerializable(typeof(DownloadLinkResponse[]))]
    // Vogen converters resolve their primitive via options.GetTypeInfo, and source generation only emits metadata for
    // types reachable from a root, so the primitives behind the Vogen ids (int, long, string) are declared explicitly.
    [JsonSerializable(typeof(int))]
    [JsonSerializable(typeof(long))]
    [JsonSerializable(typeof(string))]
    private sealed partial class NexusModsApiSerializerContext : JsonSerializerContext;

    private readonly HttpClient _httpClient;

    private readonly IDistributedCache _cache;
    private readonly DistributedCacheEntryOptions _apiKeyExpiration = new() { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1) };
    private readonly DistributedCacheEntryOptions _expiration = new() { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5) };

    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new();

    private TimeLimiter _timeLimiter = TimeLimiter.GetFromMaxCountByInterval(30, TimeSpan.FromSeconds(1));

    public NexusModsApiClient(HttpClient httpClient, IDistributedCache cache)
    {
        _httpClient = httpClient;
        _cache = cache;
    }

    private static string HashString(string value)
    {
        Span<byte> data2 = stackalloc byte[Encoding.UTF8.GetByteCount(value)];
        Encoding.UTF8.GetBytes(value, data2);
        Span<byte> data = stackalloc byte[64];
        SHA512.HashData(data2, data);
        return Convert.ToBase64String(data);
    }

    public async Task<CredentialCheck<NexusModsValidateResponse>> ValidateAPIKeyAsync(NexusModsApiKey apiKey, CancellationToken ct)
    {
        var apiKeyKey = HashString(apiKey.Value);

        try
        {
            if (await _cache.GetStringAsync(apiKeyKey, token: ct) is { } cached && !string.IsNullOrEmpty(cached))
                return CredentialCheck<NexusModsValidateResponse>.Valid(JsonSerializer.Deserialize<NexusModsValidateResponse>(cached, SerializerContext.Default.NexusModsValidateResponse)!);

            var semaphore = _locks.GetOrAdd(apiKeyKey, _ => new SemaphoreSlim(1, 1));
            await semaphore.WaitAsync(ct);
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, "v1/users/validate.json");
                request.Headers.Add("apikey", apiKey.Value);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                using var response = await _httpClient.SendAsync(request, ct);
                if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                    return CredentialCheck<NexusModsValidateResponse>.Invalid();
                if (!response.IsSuccessStatusCode)
                    return CredentialCheck<NexusModsValidateResponse>.Transient();

                var responseType = await response.Content.ReadFromJsonAsync(NexusModsApiSerializerContext.Default.ValidateResponse, ct);
                if (responseType is null)
                    return CredentialCheck<NexusModsValidateResponse>.Transient();
                if (responseType.Key != apiKey)
                    return CredentialCheck<NexusModsValidateResponse>.Invalid();

                var nexusModsValidateResponse = new NexusModsValidateResponse(
                    responseType.UserId,
                    responseType.Key,
                    responseType.Name,
                    responseType.EMail,
                    responseType.ProfileUrl,
                    responseType.IsSupporter,
                    responseType.IsPremium);

                var json = JsonSerializer.Serialize(nexusModsValidateResponse, SerializerContext.Default.NexusModsValidateResponse);
                await _cache.SetStringAsync(apiKeyKey, json, _apiKeyExpiration, token: ct);
                return CredentialCheck<NexusModsValidateResponse>.Valid(nexusModsValidateResponse);
            }
            finally
            {
                semaphore.Release();
            }
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            await _cache.RemoveAsync(apiKeyKey, CancellationToken.None);
            return CredentialCheck<NexusModsValidateResponse>.Transient();
        }
    }

    public async Task<NexusModsModInfoResponse?> GetModAsync(NexusModsGameDomain gameDomain, NexusModsModId modId, NexusModsApiKey apiKey, CancellationToken ct)
    {
        var response = (await GetCachedWithTimeLimitAsync($"/v1/games/{gameDomain}/mods/{modId}.json", NexusModsApiSerializerContext.Default.ModInfoResponse, apiKey, ct)).Value;
        if (response is null) return null;

        return new NexusModsModInfoResponse(
            response.Name,
            response.PictureUrl,
            response.Id,
            response.Version,
            response.CreatedTimestamp,
            response.UpdatedTimestamp,
            response.Author,
            response.UploadedBy,
            response.Status,
            response.Available,
            new NexusModsModInfoResponse.UserModel(
                response.User.Id,
                response.User.Name));
    }

    public async Task<ProviderFetch<NexusModsDownloadLinkResponse[]>> GetModFileLinksAsync(NexusModsGameDomain gameDomain, NexusModsModId modId, NexusModsFileId fileId, NexusModsApiKey apiKey, CancellationToken ct)
    {
        var response = await GetCachedWithTimeLimitAsync($"/v1/games/{gameDomain}/mods/{modId}/files/{fileId}/download_link.json", NexusModsApiSerializerContext.Default.DownloadLinkResponseArray, apiKey, ct);
        return response.IsSuccess
            ? ProviderFetch<NexusModsDownloadLinkResponse[]>.Success(response.Value.Select(x => new NexusModsDownloadLinkResponse(x.Url)).ToArray())
            : new ProviderFetch<NexusModsDownloadLinkResponse[]>(null, response.IsTransientFailure);
    }

    public async Task<NexusModsUpdatedModsResponse[]?> GetAllModUpdatesAsync(NexusModsGameDomain gameDomain, NexusModsModUpdatePeriod period, NexusModsApiKey apiKey, CancellationToken ct)
    {
        var periodValue = period switch
        {
            NexusModsModUpdatePeriod.Day => "1d",
            NexusModsModUpdatePeriod.Week => "1w",
            NexusModsModUpdatePeriod.Month => "1m",
            _ => "1w",
        };

        var apiKeyKey = HashString(apiKey.Value);
        var key = $"{gameDomain.Value}{apiKeyKey}{periodValue}";

        var semaphore = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await semaphore.WaitAsync(ct);
        try
        {
            await _timeLimiter;

            using var request = new HttpRequestMessage(HttpMethod.Get, $"/v1/games/{gameDomain}/mods/updated.json?period={periodValue}");
            request.Headers.Add("apikey", apiKey.Value);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            using var response = await _httpClient.SendAsync(request, ct);
            _timeLimiter = ParseResponseLimits(response);
            if (!response.IsSuccessStatusCode) return null;

            var mods = await response.Content.ReadFromJsonAsync(NexusModsApiSerializerContext.Default.UpdatedModsResponseArray, ct);

            return mods?.Select(x => new NexusModsUpdatedModsResponse(x.Id, x.LatestFileUpdateTimestamp, x.LatestModActivityTimestamp)).ToArray();
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return null;
        }
        finally
        {
            semaphore.Release();
        }
    }

    private async Task<ProviderFetch<TResponse>> GetCachedWithTimeLimitAsync<TResponse>(string url, JsonTypeInfo<TResponse?> typeInfo, NexusModsApiKey apiKey, CancellationToken ct) where TResponse : class
    {
        var apiKeyKey = HashString(apiKey.Value);
        var key = $"{url}{apiKeyKey}";
        try
        {
            if (await _cache.GetStringAsync(key, token: ct) is { } cached)
                return Deserialize(cached);

            var semaphore = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
            await semaphore.WaitAsync(ct);
            try
            {
                await _timeLimiter;

                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Add("apikey", apiKey.Value);
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

                using var response = await _httpClient.SendAsync(request, ct);
                _timeLimiter = ParseResponseLimits(response);
                if (!response.IsSuccessStatusCode) return ProviderFetch<TResponse>.FromStatus(response.StatusCode);

                var json = await response.Content.ReadAsStringAsync(ct);
                await _cache.SetStringAsync(key, json, _expiration, token: ct);
                return Deserialize(json);
            }
            finally
            {
                semaphore.Release();
            }
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            await _cache.RemoveAsync(key, CancellationToken.None);
            return e is HttpRequestException or OperationCanceledException or IOException
                ? ProviderFetch<TResponse>.Transient()
                : ProviderFetch<TResponse>.Failed();
        }

        ProviderFetch<TResponse> Deserialize(string json) =>
            JsonSerializer.Deserialize(json, typeInfo) is { } value ? ProviderFetch<TResponse>.Success(value) : ProviderFetch<TResponse>.Failed();
    }

    // Parsed defensively: the limiter only paces requests, so a missing or odd header must never discard the response.
    private static TimeLimiter ParseResponseLimits(HttpResponseMessage response)
    {
        var perSecond = new CountByIntervalAwaitableConstraint(30, TimeSpan.FromSeconds(1));

        // The hourly budget applies only once the daily one is reported as spent.
        if (Header("X-RL-Daily-Remaining") is not { } dailyText || !int.TryParse(dailyText, out var dailyRemaining) || dailyRemaining > 0)
            return TimeLimiter.Compose(perSecond);

        var constraints = new List<IAwaitableConstraint> { perSecond };

        if (int.TryParse(Header("X-RL-Hourly-Limit"), out var hourlyLimit) && hourlyLimit > 0)
            constraints.Add(new CountByIntervalAwaitableConstraint(hourlyLimit, TimeSpan.FromHours(1)));

        var now = DateTimeOffset.UtcNow;
        var hourlyReset = DateTimeOffset.TryParse(Header("X-RL-Hourly-Reset"), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var reset) && reset > now
            ? reset
            : (DateTimeOffset?) null;
        if (int.TryParse(Header("X-RL-Hourly-Remaining"), out var hourlyRemaining))
        {
            if (hourlyRemaining <= 0)
            {
                if (hourlyReset is { } until)
                    constraints.Add(new BlockUntilDateConstraint(until.UtcDateTime));
            }
            else
            {
                constraints.Add(new CountByIntervalAwaitableConstraint(hourlyRemaining, hourlyReset is { } until ? until - now : TimeSpan.FromHours(1)));
            }
        }

        return TimeLimiter.Compose(constraints.ToArray());

        string? Header(string name) => response.Headers.TryGetValues(name, out var values) ? values.FirstOrDefault() : null;
    }
}
