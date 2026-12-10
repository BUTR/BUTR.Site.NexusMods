using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.UnlinkModFromUser;

internal sealed class UnlinkModFromUserCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<UnlinkModFromUserCommand>
{
    public async ValueTask<Result> Handle(UnlinkModFromUserCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var modId = command.ModId;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();
        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            await unitOfWrite.RemoveWhereAsync<IntegrationLinkedListingEntity>(x =>
                x.TenantId == tenant
                && x.Integration.UserId == userId
                && x.Listing.ModId == modId, ct2);

            var user = await unitOfWrite.Query<AppUserEntity>()
                .Include(x => x.LinkedMods)
                .FirstOrThrowAsync(x => x.Id == userId, ct2);

            user.UnlinkMod(tenant, modId);

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}