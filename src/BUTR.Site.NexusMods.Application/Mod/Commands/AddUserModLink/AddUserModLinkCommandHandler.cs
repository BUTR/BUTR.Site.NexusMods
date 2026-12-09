using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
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

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.AddUserModLink;

internal sealed class AddUserModLinkCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider) : IAppCommandHandler<AddUserModLinkCommand>
{
    public async ValueTask<Result> Handle(AddUserModLinkCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var actingUserId = userService.UserId;
        var providerModId = command.ProviderModId;
        var userRef = command.ToUserRef();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var listing = await unitOfWrite.Query<ModListingEntity>()
            .FirstOrThrowAsync(x => x.ModProviderType == command.Provider && x.ProviderModId == providerModId, "Listing not scanned yet for this provider.", ct);

        if (userRef is UserRef.Integration integration)
        {
            var integrationUserId = integration.UserId;
            var exists = await unitOfWrite.Query<IntegrationEntity>().AnyAsync(x => x.IntegrationType == integration.Type && x.IntegrationUserId == integrationUserId, ct);
            if (!exists)
                return new NotFoundException($"No {integration.Type} integration found for that id.");

            await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
            {
                ModGrouping.EnsureMod(unitOfWrite, listing);
                await unitOfWrite.SaveChangesAsync(ct2);

                await unitOfWrite.AddOrIgnoreAsync(IntegrationLinkedListingEntity.Create(
                    tenant, integration.Type, integrationUserId,
                    command.Provider, providerModId, AppUserToModLinkType.ByStaff,
                    actingUserId, timeProvider.GetCurrentInstant()), ct2);
                await unitOfWrite.SaveChangesAsync(ct2);
            }, ct);

            return Result.Success();
        }

        var targetUserId = ((UserRef.Site) userRef).Id;
        if (targetUserId == AppUserId.None)
            return new NotFoundException("User not found!");

        if (!await unitOfWrite.Query<AppUserEntity>().AnyAsync(x => x.Id == targetUserId, ct))
            return new NotFoundException("User not found!");

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            var modId = ModGrouping.EnsureMod(unitOfWrite, listing);
            await unitOfWrite.SaveChangesAsync(ct2);

            await unitOfWrite.AddOrIgnoreAsync(AppUserLinkedModEntity.Create(
                tenant, targetUserId, modId, AppUserToModLinkType.ByStaff, actingUserId, timeProvider.GetCurrentInstant()), ct2);
            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}