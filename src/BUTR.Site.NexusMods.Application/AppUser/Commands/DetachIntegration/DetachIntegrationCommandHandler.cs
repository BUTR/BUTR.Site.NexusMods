using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.DetachIntegration;

internal sealed class DetachIntegrationCommandHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    IIntegrationServiceResolver integrationServiceResolver,
    TimeProvider timeProvider) : IAppCommandHandler<DetachIntegrationCommand>
{
    public async ValueTask<Result> Handle(DetachIntegrationCommand command, CancellationToken ct)
    {
        var userId = userService.UserId;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);

        var integrations = await unitOfWrite.Query<IntegrationEntity>().Where(x => x.UserId == userId).ToListAsync(ct);

        var toDetach = integrations.FirstOrDefault(x => x.IntegrationType == command.IntegrationType);
        if (toDetach is null)
            throw new NotFoundException($"No {command.IntegrationType} integration is linked.");

        if (command.IntegrationType.IsLoginCapable() && !integrations.Any(x => x.IntegrationType != command.IntegrationType && x.IntegrationType.IsLoginCapable()))
            throw new InvalidInputException("Cannot detach the only sign-in method of this account.");

        var now = timeProvider.GetCurrentInstant();

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            var sourceUser = await unitOfWrite.Query<AppUserEntity>().FirstOrThrowAsync(x => x.Id == userId, ct2);

            // Split this integration's listings out of any mod they share with retained listings, so the detached
            // account keeps only mods it still owns. The split-off mods follow the integration to the orphan via their
            // (unchanged) listing links. Detachment is one-way; the detach preview warns the caller beforehand.
            var straddling = await ModDetach.StraddlingListingsAsync(
                unitOfWrite.Query<IntegrationLinkedListingEntity>(),
                unitOfWrite.Query<ModListingEntity>(),
                toDetach.IntegrationType, toDetach.IntegrationUserId, ct2);
            if (straddling.Count > 0)
            {
                var splitKeys = straddling.Select(x => (x.ModId, x.ProviderType, x.ProviderModId)).ToHashSet();
                var modIds = straddling.Select(x => x.ModId).Distinct().ToList();
                var mods = await unitOfWrite.Query<ModEntity>()
                    .Include(m => m.Listings)
                    .Where(m => modIds.Contains(m.Id))
                    .ToListAsync(ct2);
                foreach (var mod in mods)
                    foreach (var listing in mod.Listings.Where(l => splitKeys.Contains((mod.Id, l.ModProviderType, l.ProviderModId))).ToArray())
                        unitOfWrite.Add(mod.SplitOff(listing));
            }

            // Marked before ownership is re-pointed, so the notification targets the account that lost the identity.
            toDetach.MarkDetached();

            // The email carries over unconfirmed; the split-off account must re-prove the address before it is trusted.
            var newUser = AppUserEntity.Register(now, email: sourceUser.Email);
            unitOfWrite.Add(newUser);
            // Credentials are protected per owner; an unreadable blob moves as is and heals on the next sign-in.
            if (integrationServiceResolver.Get(toDetach.IntegrationType).ReprotectConfiguration(toDetach, newUser.Id) is { } reprotected)
                toDetach.ConfigurationEnc = reprotected;
            toDetach.UserId = newUser.Id;

            // Webhook delivery is account-independent; direct-message mode is not, as it needs the Discord integration.
            if (sourceUser is { DiscordNotificationMode: DiscordNotificationMode.Webhook, DiscordWebhookUrl: not null })
                newUser.SetDiscordNotificationDelivery(DiscordNotificationMode.Webhook, sourceUser.DiscordWebhookUrl);

            // User-authored data is copied, not partitioned: a crash report can involve mods on both sides of the
            // split, so each account keeps the full set and the visibility filters hide whatever it cannot see.
            var feedback = await unitOfWrite.Query<AppUserCrashReportFeedbackEntity>()
                .Where(x => x.UserId == userId).ToListAsync(ct2);
            foreach (var f in feedback)
            {
                unitOfWrite.Add(new AppUserCrashReportFeedbackEntity
                {
                    TenantId = f.TenantId,
                    UserId = newUser.Id,
                    CrashReportId = f.CrashReportId,
                    Status = f.Status,
                    Comment = f.Comment,
                    User = newUser,
                });
            }

            var fingerprints = await unitOfWrite.Query<CrashReportFingerprintEntity>()
                .Where(x => x.UserId == userId).ToListAsync(ct2);
            foreach (var f in fingerprints)
            {
                unitOfWrite.Add(new CrashReportFingerprintEntity
                {
                    TenantId = f.TenantId,
                    Fingerprint = f.Fingerprint,
                    UserId = newUser.Id,
                    Status = f.Status,
                    Comment = f.Comment,
                    UpdatedAt = f.UpdatedAt,
                    User = newUser,
                });
            }

            var views = await unitOfWrite.Query<CrashReportSavedViewEntity>()
                .Where(x => x.UserId == userId).ToListAsync(ct2);
            foreach (var view in views)
                unitOfWrite.Add(CrashReportSavedViewEntity.CopyForUser(view, newUser.Id));

            var preferences = await unitOfWrite.Query<UserNotificationPreferenceEntity>()
                .Where(x => x.UserId == userId).ToListAsync(ct2);
            foreach (var preference in preferences)
                unitOfWrite.Add(UserNotificationPreferenceEntity.Create(newUser.Id, preference.Type, preference.Channels));

            // The secret ciphertext stays valid across users; it is protected with a fixed-purpose protector.
            var webhooks = await unitOfWrite.Query<WebhookSubscriptionEntity>()
                .Where(x => x.UserId == userId).ToListAsync(ct2);
            foreach (var webhook in webhooks)
            {
                var copy = WebhookSubscriptionEntity.Create(webhook.TenantId, newUser.Id, webhook.Name, webhook.Url, webhook.Secret, webhook.EventTypes, now);
                if (!webhook.Enabled)
                    copy.Update(webhook.Name, webhook.Url, webhook.EventTypes, enabled: false, now);
                unitOfWrite.Add(copy);
            }

            sourceUser.BumpMetadataVersion();

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}