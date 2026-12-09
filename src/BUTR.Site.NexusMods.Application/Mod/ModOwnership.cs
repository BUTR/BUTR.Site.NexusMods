using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Mod;

internal static class ModOwnership
{
    public static async Task<bool> OwnsAsync(IUnitOfWrite unitOfWrite, ModEntity mod, AppUserId userId, CancellationToken ct) =>
        mod.LinkedUsers.Any(u => u.UserId == userId && u.LinkType == AppUserToModLinkType.ByAPIConfirmation) ||
        await unitOfWrite.Query<ModListingEntity>().AnyAsync(l => l.ModId == mod.Id && l.IntegrationLinks.Any(il => il.Integration.UserId == userId), ct);

    public static async Task RequireOwnershipOrStaffAsync(IUnitOfWrite unitOfWrite, ModEntity mod, AppUserId userId, bool isStaff, CancellationToken ct)
    {
        if (!isStaff && !await OwnsAsync(unitOfWrite, mod, userId, ct))
            throw new AccessDeniedException("You do not own this mod.");
    }
}