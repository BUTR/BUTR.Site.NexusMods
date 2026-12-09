using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.AddSteamWorkshopToUser;

public sealed record AddSteamWorkshopToUserCommand(
    IntegrationType UserIntegrationType, string UserId, SteamWorkshopModId ModId) : IAppCommand, IHasUserRef;