using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Mod.Commands.UnlinkModFromUser;

public sealed record UnlinkModFromUserCommand(ModId ModId) : IAppCommand;