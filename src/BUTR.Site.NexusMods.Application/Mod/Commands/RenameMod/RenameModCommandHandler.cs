using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.RenameMod;

internal sealed class RenameModCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<RenameModCommand>
{
    public async ValueTask<Result> Handle(RenameModCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var role = userService.RoleFor(tenant);
        var isStaff = role.IsStaff();

        var name = command.Name?.Trim() ?? string.Empty;
        var modId = command.ModId;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var mod = await unitOfWrite.Query<ModEntity>()
            .Include(m => m.LinkedUsers)
            .FirstOrThrowAsync(m => m.Id == modId, "Mod not found.", ct);

        await ModOwnership.RequireOwnershipOrStaffAsync(unitOfWrite, mod, userId, isStaff, ct);

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            mod.Rename(ModName.From(name));

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}