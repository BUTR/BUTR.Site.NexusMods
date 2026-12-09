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

namespace BUTR.Site.NexusMods.Application.Mod.Commands.LinkListingToUser;

internal sealed class LinkListingToUserCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    IModListingVerifierResolver verifierResolver,
    TimeProvider timeProvider) : IAppCommandHandler<LinkListingToUserCommand>
{
    public async ValueTask<Result> Handle(LinkListingToUserCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;

        var provider = command.Provider;
        var providerModId = command.ProviderModId;

        if (verifierResolver.Get(provider) is not { } verifier)
            return new InvalidInputException($"Provider '{provider}' does not support listings.");

        var verification = await verifier.VerifyAsync(providerModId, ct);
        if (!verification.Exists)
            return new NotFoundException("Listing not found for this provider.");

        providerModId = verification.CanonicalProviderModId ?? providerModId;

        if (!verification.OwnedByCaller)
            return new AccessDeniedException("You are not the owner of this mod.");
        var (listingLinkType, userLinkType) = (ModListingLinkType.ByAPIConfirmation, AppUserToModLinkType.ByAPIConfirmation);

        IntegrationEntity? integration = null;
        if (userLinkType is AppUserToModLinkType.ByAPIConfirmation)
        {
            var integrationType = provider.ToIntegrationType();
            await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();
            integration = await unitOfRead.Query<IntegrationEntity>()
                .FirstOrDefaultAsync(x => x.UserId == userId && x.IntegrationType == integrationType, ct);
            if (integration is null)
                return new InvalidInputException($"Link your {integrationType} account first.");
        }

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();
        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            var listing = await ModListings.GetOrCreateListingAsync(unitOfWrite, tenant, provider, providerModId, verification.Name, ct2);

            listing.SetLinkType(listingLinkType);
            listing.SetProviderName(verification.Name);

            ModGrouping.EnsureMod(unitOfWrite, listing);

            await unitOfWrite.SaveChangesAsync(ct2);

            if (integration is not null)
            {
                await unitOfWrite.AddOrIgnoreAsync(IntegrationLinkedListingEntity.Create(
                    tenant, integration.IntegrationType, integration.IntegrationUserId,
                    provider, providerModId, userLinkType,
                    userId, timeProvider.GetCurrentInstant()), ct2);
            }
            else
            {
                var user = await unitOfWrite.Query<AppUserEntity>()
                    .Include(x => x.LinkedMods)
                    .FirstOrThrowAsync(x => x.Id == userId, ct2);
                user.LinkMod(tenant, listing.ModId!.Value, userLinkType, userId, timeProvider.GetCurrentInstant());
            }

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}