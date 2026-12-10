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

namespace BUTR.Site.NexusMods.Application.Mod.Commands.AddListingToMod;

internal sealed class AddListingToModCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    IModListingVerifierResolver verifierResolver,
    TimeProvider timeProvider) : IAppCommandHandler<AddListingToModCommand>
{
    public async ValueTask<Result> Handle(AddListingToModCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var role = userService.RoleFor(tenant);
        var isStaff = role.IsStaff();

        var modId = command.ModId;
        var provider = command.Provider;
        var providerModId = command.ProviderModId;

        if (verifierResolver.Get(provider) is not { } verifier)
            return new InvalidInputException($"Provider '{provider}' does not support listings.");

        var verification = await verifier.VerifyAsync(providerModId, ct);
        if (!verification.Exists)
            return new NotFoundException("Listing not found for this provider.");

        providerModId = verification.CanonicalProviderModId ?? providerModId;

        ModListingLinkType linkType;
        if (verification.OwnedByCaller) linkType = ModListingLinkType.ByAPIConfirmation;
        else if (isStaff) linkType = ModListingLinkType.ByStaff;
        else return new AccessDeniedException("You are not the owner of this mod.");

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var mod = await unitOfWrite.Query<ModEntity>()
            .Include(m => m.LinkedUsers)
            .FirstOrThrowAsync(m => m.Id == modId, "Mod not found.", ct);
        await ModOwnership.RequireOwnershipOrStaffAsync(unitOfWrite, mod, userId, isStaff, ct);

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            var listing = await ModListings.GetOrCreateListingAsync(unitOfWrite, tenant, provider, providerModId, verification.Name, ct2);

            listing.GroupInto(mod);
            listing.SetLinkType(linkType);
            listing.SetProviderName(verification.Name);

            await unitOfWrite.SaveChangesAsync(ct2);

            if (linkType == ModListingLinkType.ByAPIConfirmation)
            {
                var integrationType = provider.ToIntegrationType();
                var integration = await unitOfWrite.Query<IntegrationEntity>().FirstOrDefaultAsync(x => x.UserId == userId && x.IntegrationType == integrationType, ct2);
                if (integration is not null)
                {
                    await unitOfWrite.AddOrIgnoreAsync(IntegrationLinkedListingEntity.Create(
                        tenant, integration.IntegrationType, integration.IntegrationUserId,
                        provider, providerModId, AppUserToModLinkType.ByAPIConfirmation,
                        userId, timeProvider.GetCurrentInstant()), ct2);
                    await unitOfWrite.SaveChangesAsync(ct2);
                }
            }
        }, ct);

        return Result.Success();
    }
}