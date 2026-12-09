using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Mod.Services;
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

internal enum ModUserLinkOperation { Link, Unlink }

internal abstract class ModUserLinkCommandHandlerBase<TCommand>(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    IIntegrationServiceResolver integrationServiceResolver,
    TimeProvider timeProvider) : IAppCommandHandler<TCommand>
    where TCommand : IAppCommand, IHasUserRef
{
    protected ICurrentUserService UserService => userService;

    protected abstract ModUserLinkOperation Operation { get; }
    protected abstract ModProviderType ProviderType { get; }
    protected abstract ModProviderModId GetProviderModId(TCommand command);
    protected virtual ValueTask<Result?> PreAuthorizeAsync(TCommand command, AppUserId callerUserId, ApplicationRole role, CancellationToken ct) => new((Result?) null);
    protected abstract Task<Result?> ProbeUpsertAndAuthorizeAsync(TCommand command, LinkModContext context, CancellationToken ct);

    public async ValueTask<Result> Handle(TCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var role = userService.RoleFor(tenant);

        if (await PreAuthorizeAsync(command, userId, role, ct) is { } pre)
            return pre;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var targetUserId = await integrationServiceResolver.ResolveAppUserIdOrThrowAsync(unitOfWrite, command, ct);

        if (await ProbeUpsertAndAuthorizeAsync(command, new LinkModContext(tenant, userId, targetUserId, role), ct) is { } failure)
            return failure;

        if (!await unitOfWrite.Query<AppUserEntity>().AnyAsync(x => x.Id == targetUserId, ct))
            return new NotFoundException("User not found!");

        var providerModId = GetProviderModId(command);
        var listing = Operation == ModUserLinkOperation.Link
            ? await unitOfWrite.Query<ModListingEntity>().FirstOrThrowAsync(x => x.ModProviderType == ProviderType && x.ProviderModId == providerModId, ct)
            : await unitOfWrite.Query<ModListingEntity>().FirstOrDefaultAsync(x => x.ModProviderType == ProviderType && x.ProviderModId == providerModId, ct);

        // Insert-or-ignore and set-based delete, so identical concurrent requests cannot collide on the key.
        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            if (Operation == ModUserLinkOperation.Link)
            {
                var modId = ModGrouping.EnsureMod(unitOfWrite, listing!);
                await unitOfWrite.SaveChangesAsync(ct2);
                var linkType = userId == targetUserId ? AppUserToModLinkType.ByAPIConfirmation : AppUserToModLinkType.ByStaff;
                await unitOfWrite.AddOrIgnoreAsync(AppUserLinkedModEntity.Create(tenant, targetUserId, modId, linkType, userId, timeProvider.GetCurrentInstant()), ct2);
                await unitOfWrite.SaveChangesAsync(ct2);
            }
            else if (listing?.ModId is { } modId)
            {
                await unitOfWrite.RemoveWhereAsync<AppUserLinkedModEntity>(x => x.TenantId == tenant && x.UserId == targetUserId && x.ModId == modId && x.LinkType == AppUserToModLinkType.ByStaff, ct2);
            }
        }, ct);

        return Result.Success();
    }
}