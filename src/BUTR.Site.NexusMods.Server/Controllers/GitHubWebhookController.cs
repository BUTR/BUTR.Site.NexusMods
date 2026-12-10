using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.GitHub;
using BUTR.Site.NexusMods.Application.GitHub.Commands.ReceiveMergedPullRequestWebhook;
using BUTR.Site.NexusMods.Application.GitHub.Options;
using BUTR.Site.NexusMods.Application.GitHub.Services;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

using NodaTime;

using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/github/webhook"), AllowAnonymous, TenantNone]
public sealed class GitHubWebhookController(
    ICommandDispatcher commandDispatcher,
    IOptions<GitHubOptions> options) : ControllerBase
{
    private const string EventHeader = "X-GitHub-Event";
    private const string DeliveryHeader = "X-GitHub-Delivery";

    [HttpPost]
    public async Task<IActionResult> ReceiveAsync(CancellationToken ct)
    {
        var secret = options.Value.WebhookSecret;
        if (string.IsNullOrEmpty(secret))
            return NotFound(); // feature not configured: endpoint disabled

        using var ms = new MemoryStream();
        await Request.Body.CopyToAsync(ms, ct);
        var body = ms.ToArray();

        if (!GitHubWebhookSignature.IsValid(secret, body, Request.Headers[GitHubWebhookSignature.HeaderName]))
            return Unauthorized();

        // Only pull_request deliveries are relevant; everything else is acknowledged so GitHub does not retry it.
        if (!string.Equals(Request.Headers[EventHeader], "pull_request", StringComparison.Ordinal))
            return Ok();

        GitHubPullRequestWebhookPayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize(body, GitHubWebhookSerializerContext.Default.GitHubPullRequestWebhookPayload);
        }
        catch (JsonException)
        {
            return Ok(); // malformed body from a signed sender; a 200 avoids a redelivery
        }

        // Only a merged PR resolves anything.
        if (payload is not { Action: "closed", PullRequest: { Merged: true, MergedAt: { } mergedAt } pr, Repository: { FullName: { } fullName } repo })
            return Ok();

        // The delivery id keys the inbox row, so a missing one would collapse unrelated deliveries into one.
        if (!Guid.TryParse(Request.Headers[DeliveryHeader], out var deliveryId) || deliveryId == Guid.Empty)
            return BadRequest();

        await commandDispatcher.SendAsync(new ReceiveGitHubMergedPullRequestWebhookCommand(
            deliveryId,
            repo.Id,
            fullName,
            pr.Number,
            pr.Title ?? string.Empty,
            pr.Body,
            Instant.FromDateTimeOffset(mergedAt)), ct);

        return Ok();
    }
}

internal sealed record GitHubPullRequestWebhookPayload(
    [property: JsonPropertyName("action")] string? Action,
    [property: JsonPropertyName("pull_request")] GitHubPullRequestPayload? PullRequest,
    [property: JsonPropertyName("repository")] GitHubRepositoryPayload? Repository);

internal sealed record GitHubPullRequestPayload(
    [property: JsonPropertyName("number")] int Number,
    [property: JsonPropertyName("title")] string? Title,
    [property: JsonPropertyName("body")] string? Body,
    [property: JsonPropertyName("merged")] bool Merged,
    [property: JsonPropertyName("merged_at")] DateTimeOffset? MergedAt);

internal sealed record GitHubRepositoryPayload(
    [property: JsonPropertyName("id")] long Id,
    [property: JsonPropertyName("full_name")] string? FullName);

[JsonSerializable(typeof(GitHubPullRequestWebhookPayload))]
internal sealed partial class GitHubWebhookSerializerContext : JsonSerializerContext;