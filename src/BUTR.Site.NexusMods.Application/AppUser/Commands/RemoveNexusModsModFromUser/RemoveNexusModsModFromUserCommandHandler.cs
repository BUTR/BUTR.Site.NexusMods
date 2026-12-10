using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.RemoveNexusModsModFromUser;

internal sealed class RemoveNexusModsModFromUserCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    IIntegrationServiceResolver integrationServiceResolver,
    IModProbe<NexusModsModId> probe,
    TimeProvider timeProvider)
    : ModUserLinkCommandHandlerBase<RemoveNexusModsModFromUserCommand>(tenantContextAccessor, userService, unitOfWorkFactory, integrationServiceResolver, timeProvider)
{
    protected override ModUserLinkOperation Operation => ModUserLinkOperation.Unlink;
    protected override ModProviderType ProviderType => ModProviderType.NexusModsMod;
    protected override ModProviderModId GetProviderModId(RemoveNexusModsModFromUserCommand command) => command.ModId;

    protected override ValueTask<Result?> PreAuthorizeAsync(RemoveNexusModsModFromUserCommand command, AppUserId callerUserId, ApplicationRole role, CancellationToken ct) =>
        new(UserService.NexusModsUserId is null ? new AccessDeniedException("User does not have a linked Nexus Mods account!") : (Result?) null);

    protected override Task<Result?> ProbeUpsertAndAuthorizeAsync(RemoveNexusModsModFromUserCommand command, LinkModContext context, CancellationToken ct) =>
        probe.ProbeUpsertAndAuthorizeAsync(command.ModId, context, requireCallerOwnership: false, ct);
}