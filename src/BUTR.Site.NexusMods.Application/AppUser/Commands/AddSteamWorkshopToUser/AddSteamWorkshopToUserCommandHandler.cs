using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.AddSteamWorkshopToUser;

internal sealed class AddSteamWorkshopToUserCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    IIntegrationServiceResolver integrationServiceResolver,
    IModProbe<SteamWorkshopModId> probe,
    TimeProvider timeProvider)
    : ModUserLinkCommandHandlerBase<AddSteamWorkshopToUserCommand>(tenantContextAccessor, userService, unitOfWorkFactory, integrationServiceResolver, timeProvider)
{
    protected override ModUserLinkOperation Operation => ModUserLinkOperation.Link;
    protected override ModProviderType ProviderType => ModProviderType.SteamWorkshopItem;
    protected override ModProviderModId GetProviderModId(AddSteamWorkshopToUserCommand command) => command.ModId;

    protected override Task<Result?> ProbeUpsertAndAuthorizeAsync(AddSteamWorkshopToUserCommand command, LinkModContext context, CancellationToken ct) =>
        probe.ProbeUpsertAndAuthorizeAsync(command.ModId, context, requireCallerOwnership: true, ct);
}