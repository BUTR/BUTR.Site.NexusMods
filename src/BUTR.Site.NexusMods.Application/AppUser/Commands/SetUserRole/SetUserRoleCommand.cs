using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.SetUserRole;

public sealed record SetUserRoleCommand(
    AppUserId UserId, ApplicationRole Role, IntegrationType Integration) : IAppCommand;