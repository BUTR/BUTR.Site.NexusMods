using BUTR.Site.NexusMods.Application.CrashReport;
using BUTR.Site.NexusMods.Application.CrashReport.Services;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using NodaTime;
using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.GitHub.Services;

internal interface IGitHubMergedPullRequestProcessor
{
    Task<int> ProcessAsync(long repositoryId, string repositoryFullName, int pullRequestNumber, string title, string? body, Instant mergedAt, CancellationToken ct);
}

[ScopedService<IGitHubMergedPullRequestProcessor>]
internal sealed class GitHubMergedPullRequestProcessor(
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider,
    ILogger<GitHubMergedPullRequestProcessor> logger) : IGitHubMergedPullRequestProcessor
{
    public async Task<int> ProcessAsync(long repositoryId, string repositoryFullName, int pullRequestNumber, string title, string? body, Instant mergedAt, CancellationToken ct)
    {
        var fingerprints = CrashReportFingerprintReferenceParser.Parse($"{title}\n{body}", logger);
        if (fingerprints.Count == 0)
            return 0;

        var providerModId = ModProviderModId.From(repositoryId.ToString());
        var displayName = ModName.From(repositoryFullName);
        var fixedIn = $"{repositoryFullName}#{pullRequestNumber}";
        var comment = $"Fixed by {fixedIn}";
        var now = timeProvider.GetCurrentInstant();

        var applied = 0;
        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);
        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            var links = await unitOfWrite.Query<IntegrationLinkedListingEntity>()
                .Where(x => x.ModProviderType == ModProviderType.GitHubRepository && x.ProviderModId == providerModId)
                .Select(x => new { x.TenantId, UserId = x.Integration.UserId, x.CreatedAt })
                .ToListAsync(ct2);
            if (links.Count == 0)
                return; // repository not linked to any account

            await unitOfWrite.Query<ModListingEntity>()
                .Where(x => x.ModProviderType == ModProviderType.GitHubRepository && x.ProviderModId == providerModId && x.Name != displayName)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.Name, displayName), ct2);

            foreach (var link in links)
            {
                if (link.CreatedAt is { } createdAt && mergedAt < createdAt)
                    continue;

                var visibleFingerprints = await GetVisibleFingerprintsAsync(link.TenantId, link.UserId, fingerprints, ct2);
                foreach (var fingerprint in visibleFingerprints)
                {
                    // skipIfUpdatedSince: a row written after the merge (a reopen, or an earlier run) wins over the auto-resolve.
                    if (await CrashReportGroupResolution.ResolveForUserAsync(
                            unitOfWrite, link.TenantId, link.UserId, applyVisibilityCheck: false,
                            fingerprint, CrashReportFingerprintStatus.Fixed, comment, now, ct2, fixedIn, skipIfUpdatedSince: mergedAt))
                        applied++;
                }
            }

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return applied;
    }

    private async Task<List<string>> GetVisibleFingerprintsAsync(TenantId tenant, AppUserId userId, IEnumerable<string> fingerprints, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(tenant);
        var visible = new List<string>();
        foreach (var fingerprint in fingerprints)
        {
            if (await CrashReportGroupResolution.CanSeeGroupAsync(unitOfRead, tenant, userId, fingerprint, ct))
                visible.Add(fingerprint);
        }
        return visible;
    }
}