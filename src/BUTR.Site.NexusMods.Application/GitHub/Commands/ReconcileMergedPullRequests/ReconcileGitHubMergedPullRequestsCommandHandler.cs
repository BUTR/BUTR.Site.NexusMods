using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.GitHub.HttpClients;
using BUTR.Site.NexusMods.Application.GitHub.Services;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using NodaTime;
using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.GitHub.Commands.ReconcileMergedPullRequests;

internal sealed class ReconcileGitHubMergedPullRequestsCommandHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    [FromKeyedServices(IntegrationType.GitHub)] IIntegrationService integrationService,
    IGitHubAPIClient gitHubApiClient,
    IGitHubClient gitHubClient,
    IGitHubMergedPullRequestProcessor processor,
    TimeProvider timeProvider,
    ILogger<ReconcileGitHubMergedPullRequestsCommandHandler> logger) : IAppCommandHandler<ReconcileGitHubMergedPullRequestsCommand, ReconcileGitHubMergedPullRequestsResult>
{
    private static readonly Duration Window = Duration.FromHours(48);

    public async ValueTask<Result<ReconcileGitHubMergedPullRequestsResult?>> Handle(ReconcileGitHubMergedPullRequestsCommand command, CancellationToken ct)
    {
        var now = timeProvider.GetCurrentInstant();
        var since = now - Window;

        List<(string ProviderModId, IntegrationUserId IntegrationUserId)> pairs;
        await using (var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(TenantId.None))
        {
            pairs = (await unitOfRead.Query<IntegrationLinkedListingEntity>()
                    .Where(x => x.ModProviderType == ModProviderType.GitHubRepository)
                    .Select(x => new { x.ProviderModId, x.IntegrationUserId })
                    .Distinct()
                    .ToListAsync(ct))
                .Select(x => ((string) x.ProviderModId, x.IntegrationUserId))
                .ToList();
        }

        var applied = 0;
        var failures = new List<string>();
        foreach (var repo in pairs.GroupBy(x => x.ProviderModId))
        {
            ct.ThrowIfCancellationRequested();

            if (!long.TryParse(repo.Key, out var repositoryId))
                continue;

            try
            {
                string? token = null;
                foreach (var owner in repo)
                {
                    token = await TryGetTokenAsync(owner.IntegrationUserId, now, ct);
                    if (token is not null) break;
                }
                if (token is null)
                    continue;

                applied += await ReconcileRepositoryAsync(token, repositoryId, since, failures, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogError(e, "GitHub PR reconciliation failed for repository {RepositoryId}", repositoryId);
                failures.Add($"Repository {repositoryId}: {e.Message}");
            }
        }

        return new ReconcileGitHubMergedPullRequestsResult(applied, failures);
    }

    internal async Task<int> ReconcileRepositoryAsync(string token, long repositoryId, Instant since, List<string> failures, CancellationToken ct)
    {
        if (await gitHubApiClient.GetRepositoryByIdAsync(token, repositoryId, ct) is not { } repository)
            return 0;

        var repositoryFullName = GitHubRepositoryId.From(repository.FullName);
        var pullRequests = await gitHubApiClient.GetRecentlyClosedPullRequestsAsync(token, repositoryFullName, ct);

        var applied = 0;
        foreach (var pr in pullRequests)
        {
            if (pr.MergedAt is not { } mergedAt || mergedAt < since)
                continue;

            try
            {
                applied += await processor.ProcessAsync(repository.Id, repository.FullName, pr.Number, pr.Title, pr.Body, mergedAt, ct);
            }
            catch (Exception e) when (!ct.IsCancellationRequested)
            {
                logger.LogError(e, "GitHub PR reconciliation failed for {Repository}#{PullRequest}", repository.FullName, pr.Number);
                failures.Add($"{repository.FullName}#{pr.Number}: {e.Message}");
            }
        }
        return applied;
    }

    private async Task<string?> TryGetTokenAsync(IntegrationUserId integrationUserId, Instant now, CancellationToken ct)
    {
        var (integration, configuration) = await integrationService.GetData(integrationUserId, SerializerContext.Default.GitHubConfiguration, ct);
        if (integration is null || configuration is null)
            return null;

        if (configuration.AccessTokenExpiresAt > now)
            return configuration.AccessToken;

        if (string.IsNullOrWhiteSpace(configuration.RefreshToken))
            return null;

        var refresh = await gitHubClient.RefreshTokensAsync(configuration.RefreshToken, ct);
        if (refresh.Value is not { } tokens)
            return null;

        await integrationService.UpdateConfigurationAsync(integration.UserId,
            configuration.WithRefreshedTokens(tokens.AccessToken, tokens.RefreshToken, tokens.ExpiresIn, tokens.RefreshTokenExpiresIn, now),
            SerializerContext.Default.GitHubConfiguration, ct);

        return tokens.AccessToken;
    }
}