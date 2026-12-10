using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.SplitModListing;

internal sealed class SplitModListingCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<SplitModListingCommand>
{
    public async ValueTask<Result> Handle(SplitModListingCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var role = userService.RoleFor(tenant);
        var isStaff = role.IsStaff();

        var sourceId = command.ModId;
        var provider = command.Provider;
        var providerModId = command.ProviderModId;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var source = await unitOfWrite.Query<ModEntity>()
            .Include(m => m.Listings)
            .Include(m => m.LinkedUsers)
            .FirstOrThrowAsync(m => m.Id == sourceId, "Mod not found.", ct);

        await ModOwnership.RequireOwnershipOrStaffAsync(unitOfWrite, source, userId, isStaff, ct);

        var listing = source.Listings.FirstOrDefault(l => l.ModProviderType == provider && l.ProviderModId == providerModId);
        if (listing is null)
            throw new NotFoundException("Listing not found on this mod.");

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            var newMod = source.SplitOff(listing);
            unitOfWrite.Add(newMod);

            foreach (var linkType in source.LinkedUsers.Where(u => u.UserId == userId).Select(u => u.LinkType).Distinct())
                unitOfWrite.Add(AppUserLinkedModEntity.Create(tenant, userId, newMod.Id, linkType));

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}