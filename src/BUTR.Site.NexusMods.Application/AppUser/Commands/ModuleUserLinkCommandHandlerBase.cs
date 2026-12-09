using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands;

internal abstract class ModuleUserLinkCommandHandlerBase<TCommand>(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    IIntegrationServiceResolver integrationServiceResolver,
    TimeProvider timeProvider) : IAppCommandHandler<TCommand>
    where TCommand : IAppCommand, IHasUserRef
{
    protected abstract ModUserLinkOperation Operation { get; }
    protected abstract ModuleId GetModuleId(TCommand command);
    protected abstract string StaffRequirementMessage { get; }

    public async ValueTask<Result> Handle(TCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var actingUserId = userService.UserId;

        var role = userService.RoleFor(tenant);
        if (!role.IsStaff())
            return new AccessDeniedException(StaffRequirementMessage);

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var userId = await integrationServiceResolver.ResolveAppUserIdOrThrowAsync(unitOfWrite, command, ct);

        if (!await unitOfWrite.Query<AppUserEntity>().AnyAsync(x => x.Id == userId, ct))
            return new NotFoundException("User not found!");

        var moduleId = GetModuleId(command);

        // Insert-or-ignore and set-based delete, so identical concurrent requests cannot collide on the key.
        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            if (Operation == ModUserLinkOperation.Link)
            {
                await unitOfWrite.AddOrIgnoreAsync(AppUserLinkedModuleEntity.Create(tenant, userId, moduleId, AppUserToModuleLinkType.ByStaff, actingUserId, timeProvider.GetCurrentInstant()), ct2);
                await unitOfWrite.SaveChangesAsync(ct2);
            }
            else
            {
                await unitOfWrite.RemoveWhereAsync<AppUserLinkedModuleEntity>(x => x.TenantId == tenant && x.UserId == userId && x.ModuleId == moduleId && x.LinkType == AppUserToModuleLinkType.ByStaff, ct2);
            }
        }, ct);

        return Result.Success();
    }
}