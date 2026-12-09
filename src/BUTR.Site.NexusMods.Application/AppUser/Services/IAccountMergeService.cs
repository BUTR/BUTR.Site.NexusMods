using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.AppUser.Services;

public interface IAccountMergeService
{
    Task<AccountMergeConflictModel> GetConflictAsync(AppUserId otherUserId, AppUserId callerUserId, CancellationToken ct);

    Task<Result> MergeAsync(AppUserId sourceUserId, AppUserId targetUserId, CancellationToken ct);

    Task<Result<LinkIntegrationResultModel?>?> TryResolveConflictAsync(IIntegrationService integrationService, IntegrationUserId providerId, AppUserId userId, bool merge, CancellationToken ct);
}