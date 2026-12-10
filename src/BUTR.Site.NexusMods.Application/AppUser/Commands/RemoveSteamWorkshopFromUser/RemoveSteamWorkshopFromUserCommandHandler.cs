using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.RemoveSteamWorkshopFromUser;

internal sealed class RemoveSteamWorkshopFromUserCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    IIntegrationServiceResolver integrationServiceResolver,
    IModProbe<SteamWorkshopModId> probe,
    TimeProvider timeProvider)
    : ModUserLinkCommandHandlerBase<RemoveSteamWorkshopFromUserCommand>(tenantContextAccessor, userService, unitOfWorkFactory, integrationServiceResolver, timeProvider)
{
    protected override ModUserLinkOperation Operation => ModUserLinkOperation.Unlink;
    protected override ModProviderType ProviderType => ModProviderType.SteamWorkshopItem;
    protected override ModProviderModId GetProviderModId(RemoveSteamWorkshopFromUserCommand command) => command.ModId;

    protected override Task<Result?> ProbeUpsertAndAuthorizeAsync(RemoveSteamWorkshopFromUserCommand command, LinkModContext context, CancellationToken ct) =>
        probe.ProbeUpsertAndAuthorizeAsync(command.ModId, context, requireCallerOwnership: false, ct);
}