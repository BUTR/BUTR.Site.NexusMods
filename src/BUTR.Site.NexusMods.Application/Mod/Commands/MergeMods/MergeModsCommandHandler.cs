using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.MergeMods;

internal sealed class MergeModsCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<MergeModsCommand>
{
    public async ValueTask<Result> Handle(MergeModsCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var role = userService.RoleFor(tenant);
        var isStaff = role.IsStaff();

        var sourceId = command.ModId;
        var targetId = command.TargetModId;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var source = await unitOfWrite.Query<ModEntity>()
            .Include(m => m.Listings)
            .Include(m => m.LinkedUsers)
            .FirstOrThrowAsync(m => m.Id == sourceId, "Mod not found.", ct);
        var target = await unitOfWrite.Query<ModEntity>()
            .Include(m => m.Listings)
            .Include(m => m.LinkedUsers)
            .FirstOrThrowAsync(m => m.Id == targetId, "Mod not found.", ct);

        if (!isStaff && (!await ModOwnership.OwnsAsync(unitOfWrite, source, userId, ct) || !await ModOwnership.OwnsAsync(unitOfWrite, target, userId, ct)))
            throw new AccessDeniedException("You must own both mods to merge them.");

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            target.MergeFrom(source);

            var targetKeys = target.LinkedUsers.Select(u => (u.UserId, u.LinkType)).ToHashSet();
            foreach (var link in source.LinkedUsers.ToArray())
            {
                if (targetKeys.Add((link.UserId, link.LinkType)))
                    unitOfWrite.Add(AppUserLinkedModEntity.Create(tenant, link.UserId, targetId, link.LinkType));
                unitOfWrite.Remove(link);
            }

            unitOfWrite.Remove(source);

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}