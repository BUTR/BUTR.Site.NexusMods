using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Notifications.Services;

[ScopedService<IModuleDistributionNotifier>]
internal sealed class ModuleDistributionNotifier(
    INotificationService notificationService) : IModuleDistributionNotifier
{
    public async Task NotifyNewExposuresAsync(
        IUnitOfWrite unitOfWrite,
        ModProviderType provider,
        ModProviderModId providerModId,
        IReadOnlyCollection<ModuleId> newlyExposedModuleIds,
        CancellationToken ct)
    {
        if (newlyExposedModuleIds.Count == 0)
            return;

        var grantUsers = unitOfWrite.Query<AppUserLinkedModuleEntity>()
            .Where(x => newlyExposedModuleIds.Contains(x.ModuleId))
            .Select(x => x.UserId);
        var listingOwnerUsers = unitOfWrite.Query<ModListingEntity>()
            .Where(l => l.LinkedModules.Any(m => newlyExposedModuleIds.Contains(m.ModuleId)))
            .SelectMany(l => l.IntegrationLinks)
            .Select(il => il.Integration.UserId);
        var candidateUserIds = await grantUsers.Union(listingOwnerUsers).Distinct().ToListAsync(ct);
        if (candidateUserIds.Count == 0)
            return;

        var ownerUserIds = await unitOfWrite.Query<ModListingEntity>()
            .Where(l => l.ModProviderType == provider && l.ProviderModId == providerModId)
            .SelectMany(l => l.IntegrationLinks)
            .Select(il => il.Integration.UserId)
            .Distinct()
            .ToListAsync(ct);

        var targetUserIds = candidateUserIds.Where(id => !ownerUserIds.Contains(id)).ToList();
        if (targetUserIds.Count == 0)
            return;

        var providerLabel = provider == ModProviderType.SteamWorkshopItem ? "Steam Workshop" : "Nexus Mods";
        var moduleList = string.Join(", ", newlyExposedModuleIds.Select(m => (string) m));
        await notificationService.EnqueueAsync(unitOfWrite, targetUserIds, NotificationType.ModuleIdDistributedByAnotherAuthor, new NotificationMessage(
            "Another author distributes a Module Id you use",
            $"A {providerLabel} listing ({(string) providerModId}) was found to distribute module id(s) you use: {moduleList}."), ct);
    }
}