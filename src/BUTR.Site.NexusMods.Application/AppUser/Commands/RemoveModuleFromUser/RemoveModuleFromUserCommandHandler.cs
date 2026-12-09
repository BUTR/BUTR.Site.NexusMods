using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Services;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.RemoveModuleFromUser;

internal sealed class RemoveModuleFromUserCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    IIntegrationServiceResolver integrationServiceResolver,
    TimeProvider timeProvider)
    : ModuleUserLinkCommandHandlerBase<RemoveModuleFromUserCommand>(tenantContextAccessor, userService, unitOfWorkFactory, integrationServiceResolver, timeProvider)
{
    protected override ModUserLinkOperation Operation => ModUserLinkOperation.Unlink;
    protected override ModuleId GetModuleId(RemoveModuleFromUserCommand command) => command.ModuleId;
    protected override string StaffRequirementMessage => "Only staff can revoke module ownership.";
}