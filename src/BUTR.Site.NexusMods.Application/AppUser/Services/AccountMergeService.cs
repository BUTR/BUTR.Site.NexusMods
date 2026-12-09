using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Eventing.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.AppUser.Services;

[ScopedService<IAccountMergeService>]
internal sealed class AccountMergeService(
    IUnitOfWorkFactory unitOfWorkFactory,
    IAccountMergeTicketStore mergeTicketStore,
    IIntegrationServiceResolver integrationServiceResolver,
    IApiKeyAuthenticator apiKeyAuthenticator) : IAccountMergeService
{
    public async Task<AccountMergeConflictModel> GetConflictAsync(AppUserId otherUserId, AppUserId callerUserId, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(TenantId.None);

        var otherTypes = await unitOfRead.Query<IntegrationEntity>()
            .Where(x => x.UserId == otherUserId).Select(x => x.IntegrationType).ToListAsync(ct);
        var callerTypes = await unitOfRead.Query<IntegrationEntity>()
            .Where(x => x.UserId == callerUserId).Select(x => x.IntegrationType).ToListAsync(ct);

        var roles = await EffectiveRoleQueries.EffectiveRolesByTenantAsync(
            unitOfRead.Query<AppUserRoleGrantEntity>(), unitOfRead.Query<IntegrationEntity>(), otherUserId, ct);

        return new AccountMergeConflictModel
        {
            Integrations = otherTypes.ToArray(),
            LinkedListingCount = await unitOfRead.Query<IntegrationLinkedListingEntity>().CountAsync(x => x.Integration.UserId == otherUserId, ct),
            StaffModGrantCount = await unitOfRead.Query<AppUserLinkedModEntity>().CountAsync(x => x.UserId == otherUserId, ct),
            ModuleGrantCount = await unitOfRead.Query<AppUserLinkedModuleEntity>().CountAsync(x => x.UserId == otherUserId, ct),
            ApiKeyCount = await unitOfRead.Query<ApiKeyEntity>().CountAsync(x => x.UserId == otherUserId && x.RevokedAt == null, ct),
            WebhookSubscriptionCount = await unitOfRead.Query<WebhookSubscriptionEntity>().CountAsync(x => x.UserId == otherUserId, ct),
            Roles = roles.Select(x => $"{x.Key.Value}:{x.Value.Value}").ToArray(),
            CanMerge = !otherTypes.Intersect(callerTypes).Any(),
        };
    }

    public async Task<Result<LinkIntegrationResultModel?>?> TryResolveConflictAsync(IIntegrationService integrationService, IntegrationUserId providerId, AppUserId userId, bool merge, CancellationToken ct)
    {
        var existing = await integrationService.GetIntegration(providerId, ct);
        if (existing is null || existing.UserId == userId)
            return null;

        // A non-login identity (Discord/GitHub/GOG) does not prove ownership of the account it is on, so it never moves
        // accounts implicitly: a compromised link could otherwise take over the account and its roles. The current
        // owner must unlink it first.
        if (!existing.IntegrationType.IsLoginCapable())
            return new ConflictException("This identity is already linked to another account. Unlink it from that account before linking it here.");

        // A login-capable identity (Nexus Mods/Steam) proves ownership of the source account, so merging it into the
        // caller is allowed behind a confirmation. The confirmation carries a ticket for the verification this request
        // has already spent, so redeeming it needs no second provider round-trip.
        if (!merge)
        {
            var conflict = await GetConflictAsync(existing.UserId, userId, ct);
            if (conflict.CanMerge)
                conflict = conflict with { MergeTicket = mergeTicketStore.Issue(userId, existing.UserId, existing.IntegrationType, providerId) };
            return LinkIntegrationResultModel.MergeRequired(conflict);
        }

        var mergeResult = await MergeAsync(existing.UserId, userId, ct);
        if (mergeResult.IsFailure)
            return mergeResult.Error;

        return null;
    }

    public async Task<Result> MergeAsync(AppUserId sourceUserId, AppUserId targetUserId, CancellationToken ct)
    {
        if (sourceUserId == targetUserId)
            return Result.Success();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);

        var sourceIntegrations = await unitOfWrite.Query<IntegrationEntity>()
            .Where(x => x.UserId == sourceUserId).ToListAsync(ct);
        var targetTypes = await unitOfWrite.Query<IntegrationEntity>()
            .Where(x => x.UserId == targetUserId).Select(x => x.IntegrationType).ToListAsync(ct);
        if (sourceIntegrations.Any(x => targetTypes.Contains(x.IntegrationType)))
            return new InvalidInputException("Both accounts link an identity of the same type — detach one first.");

        var movedKeyPrefixes = await unitOfWrite.Query<ApiKeyEntity>()
            .Where(x => x.UserId == sourceUserId).Select(x => x.KeyPrefix).ToListAsync(ct);

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            var targetUser = await unitOfWrite.Query<AppUserEntity>().FirstOrThrowAsync(x => x.Id == targetUserId, ct2);
            var sourceUser = await unitOfWrite.Query<AppUserEntity>().FirstOrThrowAsync(x => x.Id == sourceUserId, ct2);

            // Credentials are protected per owner; an unreadable blob moves as is and heals on the next sign-in.
            foreach (var integration in sourceIntegrations)
            {
                if (integrationServiceResolver.Get(integration.IntegrationType).ReprotectConfiguration(integration, targetUserId) is { } reprotected)
                    integration.ConfigurationEnc = reprotected;
                integration.UserId = targetUserId;
            }

            // Removing the source row cascades its keys, subscriptions and preferences, so they are moved first.
            await unitOfWrite.Query<ApiKeyEntity>()
                .Where(x => x.UserId == sourceUserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.UserId, targetUserId), ct2);
            await unitOfWrite.Query<WebhookSubscriptionEntity>()
                .Where(x => x.UserId == sourceUserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.UserId, targetUserId), ct2);

            var targetPreferenceTypes = await unitOfWrite.Query<UserNotificationPreferenceEntity>()
                .Where(x => x.UserId == targetUserId).Select(x => x.Type).ToListAsync(ct2);
            var sourcePreferences = await unitOfWrite.Query<UserNotificationPreferenceEntity>()
                .AsNoTracking()
                .Where(x => x.UserId == sourceUserId && !targetPreferenceTypes.Contains(x.Type)).ToListAsync(ct2);
            foreach (var preference in sourcePreferences)
                unitOfWrite.Add(UserNotificationPreferenceEntity.Create(targetUserId, preference.Type, preference.Channels));

            if (targetUser is { DiscordNotificationMode: DiscordNotificationMode.DirectMessage, DiscordWebhookUrl: null }
                && sourceUser is { DiscordNotificationMode: DiscordNotificationMode.Webhook, DiscordWebhookUrl: not null })
                targetUser.SetDiscordNotificationDelivery(DiscordNotificationMode.Webhook, sourceUser.DiscordWebhookUrl);

            var sourceModLinks = await unitOfWrite.Query<AppUserLinkedModEntity>()
                .Where(x => x.UserId == sourceUserId).ToListAsync(ct2);
            var targetModKeys = (await unitOfWrite.Query<AppUserLinkedModEntity>()
                    .Where(x => x.UserId == targetUserId)
                    .Select(x => new { x.TenantId, x.ModId, x.LinkType }).ToListAsync(ct2))
                .Select(x => (x.TenantId, x.ModId, x.LinkType)).ToHashSet();
            foreach (var link in sourceModLinks)
            {
                if (targetModKeys.Add((link.TenantId, link.ModId, link.LinkType)))
                    unitOfWrite.Add(AppUserLinkedModEntity.Create(link.TenantId, targetUserId, link.ModId, link.LinkType, link.CreatedBy, link.CreatedAt));
                unitOfWrite.Remove(link);
            }

            var sourceModuleLinks = await unitOfWrite.Query<AppUserLinkedModuleEntity>()
                .Where(x => x.UserId == sourceUserId).ToListAsync(ct2);
            var targetModuleKeys = (await unitOfWrite.Query<AppUserLinkedModuleEntity>()
                    .Where(x => x.UserId == targetUserId)
                    .Select(x => new { x.TenantId, x.ModuleId, x.LinkType }).ToListAsync(ct2))
                .Select(x => (x.TenantId, x.ModuleId, x.LinkType)).ToHashSet();
            foreach (var link in sourceModuleLinks)
            {
                if (targetModuleKeys.Add((link.TenantId, link.ModuleId, link.LinkType)))
                    unitOfWrite.Add(AppUserLinkedModuleEntity.Create(link.TenantId, targetUserId, link.ModuleId, link.LinkType, link.CreatedBy, link.CreatedAt));
                unitOfWrite.Remove(link);
            }

            // Role grants are not touched: they key on the login identity, and the integrations moving to the target
            // carry their grants with them, so the target's effective role already reflects the merge.

            var sourceFeedback = await unitOfWrite.Query<AppUserCrashReportFeedbackEntity>()
                .Where(x => x.UserId == sourceUserId).ToListAsync(ct2);
            var targetFeedbackKeys = (await unitOfWrite.Query<AppUserCrashReportFeedbackEntity>()
                    .Where(x => x.UserId == targetUserId)
                    .Select(x => new { x.TenantId, x.CrashReportId }).ToListAsync(ct2))
                .Select(x => (x.TenantId, x.CrashReportId)).ToHashSet();
            foreach (var feedback in sourceFeedback)
            {
                if (targetFeedbackKeys.Add((feedback.TenantId, feedback.CrashReportId)))
                {
                    unitOfWrite.Add(new AppUserCrashReportFeedbackEntity
                    {
                        TenantId = feedback.TenantId,
                        UserId = targetUserId,
                        CrashReportId = feedback.CrashReportId,
                        Status = feedback.Status,
                        Comment = feedback.Comment,
                        User = targetUser,
                    });
                }
                unitOfWrite.Remove(feedback);
            }

            var sourceViews = await unitOfWrite.Query<CrashReportSavedViewEntity>().Where(x => x.UserId == sourceUserId).ToListAsync(ct2);
            foreach (var view in sourceViews)
            {
                unitOfWrite.Add(CrashReportSavedViewEntity.CopyForUser(view, targetUserId));
                unitOfWrite.Remove(view);
            }

            await unitOfWrite.Query<CrashReportFingerprintEntity>()
                .Where(x => x.UserId == sourceUserId &&
                            unitOfWrite.Query<CrashReportFingerprintEntity>().Any(t => t.UserId == targetUserId && t.TenantId == x.TenantId && t.Fingerprint == x.Fingerprint))
                .ExecuteDeleteAsync(ct2);
            await unitOfWrite.Query<CrashReportFingerprintEntity>()
                .Where(x => x.UserId == sourceUserId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.UserId, targetUserId), ct2);

            // Raises the token-state event, so the cached state of the removed account is dropped after commit.
            sourceUser.RevokeAllTokens();
            unitOfWrite.Remove(sourceUser);

            targetUser.BumpMetadataVersion();

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        foreach (var prefix in movedKeyPrefixes)
            apiKeyAuthenticator.Invalidate(prefix);

        return Result.Success();
    }
}