using BUTR.Site.NexusMods.Application.Shared.Commands;

namespace BUTR.Site.NexusMods.Application.Discord.Commands.AddDiscordToUser;

public sealed record AddDiscordToUserCommand(
    string Code,
    bool Merge = false) : IOAuthLinkCommand;