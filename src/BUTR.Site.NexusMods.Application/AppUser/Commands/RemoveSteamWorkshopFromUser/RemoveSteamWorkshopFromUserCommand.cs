using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.RemoveSteamWorkshopFromUser;

public sealed record RemoveSteamWorkshopFromUserCommand(
    IntegrationType UserIntegrationType, string UserId, SteamWorkshopModId ModId) : IAppCommand, IHasUserRef;