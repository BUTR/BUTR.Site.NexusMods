using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.RemoveUserModLink;

internal sealed class RemoveUserModLinkCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<RemoveUserModLinkCommand>
{
    public async ValueTask<Result> Handle(RemoveUserModLinkCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = command.UserId;
        var modId = command.ModId;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            if (command.UserIntegrationType is not IntegrationType.None)
            {
                await unitOfWrite.RemoveWhereAsync<IntegrationLinkedListingEntity>(x =>
                    x.TenantId == tenant
                    && x.IntegrationType == command.UserIntegrationType
                    && x.LinkType == AppUserToModLinkType.ByStaff
                    && x.Integration.UserId == userId
                    && x.Listing.ModId == modId, ct2);

                await unitOfWrite.SaveChangesAsync(ct2);
                return;
            }

            if (command.LinkType is AppUserToModLinkType.ByAPIConfirmation)
            {
                await unitOfWrite.RemoveWhereAsync<IntegrationLinkedListingEntity>(x =>
                    x.TenantId == tenant
                    && x.LinkType == command.LinkType
                    && x.Integration.UserId == userId
                    && x.Listing.ModId == modId, ct2);
            }

            var user = await unitOfWrite.Query<AppUserEntity>()
                .Include(x => x.LinkedMods)
                .FirstOrThrowAsync(x => x.Id == userId, ct2);

            user.UnlinkMod(tenant, modId, command.LinkType);

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}