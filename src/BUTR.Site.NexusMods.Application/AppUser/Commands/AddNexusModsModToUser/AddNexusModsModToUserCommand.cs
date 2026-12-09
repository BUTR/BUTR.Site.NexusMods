using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.AddNexusModsModToUser;

public sealed record AddNexusModsModToUserCommand(
    IntegrationType UserIntegrationType, string UserId, NexusModsModId ModId) : IAppCommand, IHasUserRef;