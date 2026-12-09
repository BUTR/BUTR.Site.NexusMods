using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.AddModuleToUser;

public sealed record AddModuleToUserCommand(
    IntegrationType UserIntegrationType, string UserId, ModuleId ModuleId) : IAppCommand, IHasUserRef;