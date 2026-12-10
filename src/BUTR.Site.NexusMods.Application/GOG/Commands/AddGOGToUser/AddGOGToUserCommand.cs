using BUTR.Site.NexusMods.Application.Shared.Commands;

namespace BUTR.Site.NexusMods.Application.GOG.Commands.AddGOGToUser;

public sealed record AddGOGToUserCommand(
    string Code,
    bool Merge = false) : IOAuthLinkCommand;