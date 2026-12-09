using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.RemoveUserModLink;

public sealed record RemoveUserModLinkCommand(
    AppUserId UserId, ModId ModId, AppUserToModLinkType LinkType, IntegrationType UserIntegrationType = IntegrationType.None) : IAppCommand;