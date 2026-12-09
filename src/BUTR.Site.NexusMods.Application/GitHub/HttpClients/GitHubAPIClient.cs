using BUTR.Site.NexusMods.Application.GitHub.Models;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Application.GitHub.HttpClients;

internal sealed partial class GitHubAPIClient : IGitHubAPIClient
{
    private sealed record UserInfoModel(
        [property: JsonPropertyName("id")] long Id,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("login")] string Login);

    private sealed record RepositoryModel(
        [property: JsonPropertyName("id")] long Id,
        [property: JsonPropertyName("full_name")] string FullName,
        [property: JsonPropertyName("permissions")] RepositoryPermissions? Permissions);

    private sealed record RepositoryPermissions(
        [property: JsonPropertyName("admin")] bool Admin,
        [property: JsonPropertyName("push")] bool Push);

    private sealed record PullRequestModel(
        [property: JsonPropertyName("number")] int Number,
        [property: JsonPropertyName("title")] string? Title,
        [property: JsonPropertyName("body")] string? Body,
        [property: JsonPropertyName("merged_at")] DateTimeOffset? MergedAt);

    [JsonSerializable(typeof(UserInfoModel))]
    [JsonSerializable(typeof(RepositoryModel))]
    [JsonSerializable(typeof(PullRequestModel[]))]
    private sealed partial class GitHubAPISerializerContext : JsonSerializerContext;

    private readonly HttpClient _httpClient;

    public GitHubAPIClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<GitHubUserInfoModel?> GetUserInfoAsync(string accessToken, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "user");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return null;

        var userInfo = await response.Content.ReadFromJsonAsync(GitHubAPISerializerContext.Default.UserInfoModel, ct);
        if (userInfo is null) return null;

        return new GitHubUserInfoModel(userInfo.Id, userInfo.Name, userInfo.Login);
    }

    public async Task<CredentialCheck<GitHubUserInfoModel>> CheckUserAsync(string accessToken, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "user");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        HttpResponseMessage response;
        try
        {
            response = await _httpClient.SendAsync(request, ct);
        }
        catch when (!ct.IsCancellationRequested)
        {
            return CredentialCheck<GitHubUserInfoModel>.Transient();
        }

        using (response)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return CredentialCheck<GitHubUserInfoModel>.Invalid();
            if (!response.IsSuccessStatusCode)
                return CredentialCheck<GitHubUserInfoModel>.Transient();

            var userInfo = await response.Content.ReadFromJsonAsync(GitHubAPISerializerContext.Default.UserInfoModel, ct);
            if (userInfo is null)
                return CredentialCheck<GitHubUserInfoModel>.Transient();

            return CredentialCheck<GitHubUserInfoModel>.Valid(new GitHubUserInfoModel(userInfo.Id, userInfo.Name, userInfo.Login));
        }
    }

    public Task<GitHubRepositoryModel?> GetRepositoryAsync(string accessToken, GitHubRepositoryId repositoryId, CancellationToken ct) =>
        GetRepositoryAsync(accessToken, $"repos/{repositoryId.Value}", ct);

    public Task<GitHubRepositoryModel?> GetRepositoryByIdAsync(string accessToken, long repositoryId, CancellationToken ct) =>
        GetRepositoryAsync(accessToken, $"repositories/{repositoryId}", ct);

    public async Task<IReadOnlyList<GitHubPullRequestModel>> GetRecentlyClosedPullRequestsAsync(string accessToken, GitHubRepositoryId repositoryId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"repos/{repositoryId.Value}/pulls?state=closed&sort=updated&direction=desc&per_page=100");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await _httpClient.SendAsync(request, ct);
        // An outage must surface as a reconcile failure, not as a repository without merged pull requests.
        response.EnsureSuccessStatusCode();

        var items = await response.Content.ReadFromJsonAsync(GitHubAPISerializerContext.Default.PullRequestModelArray, ct);
        if (items is null) return [];

        return Array.ConvertAll(items, x => new GitHubPullRequestModel(
            x.Number, x.Title ?? string.Empty, x.Body,
            x.MergedAt is { } merged ? Instant.FromDateTimeOffset(merged) : null));
    }

    private async Task<GitHubRepositoryModel?> GetRepositoryAsync(string accessToken, string requestUri, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await _httpClient.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode) return null;

        var repo = await response.Content.ReadFromJsonAsync(GitHubAPISerializerContext.Default.RepositoryModel, ct);
        if (repo is null) return null;

        var canManage = repo.Permissions is { } p && (p.Admin || p.Push);
        return new GitHubRepositoryModel(repo.Id, repo.FullName, canManage);
    }
}