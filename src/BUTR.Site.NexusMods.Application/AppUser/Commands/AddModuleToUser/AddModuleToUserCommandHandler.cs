using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Services;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.AddModuleToUser;

internal sealed class AddModuleToUserCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    IIntegrationServiceResolver integrationServiceResolver,
    TimeProvider timeProvider)
    : ModuleUserLinkCommandHandlerBase<AddModuleToUserCommand>(tenantContextAccessor, userService, unitOfWorkFactory, integrationServiceResolver, timeProvider)
{
    protected override ModUserLinkOperation Operation => ModUserLinkOperation.Link;
    protected override ModuleId GetModuleId(AddModuleToUserCommand command) => command.ModuleId;
    protected override string StaffRequirementMessage => "Only staff can grant module ownership.";
}