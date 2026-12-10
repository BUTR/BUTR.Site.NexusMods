using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.Steam.Commands.AddSteamToUser;

public sealed record AddSteamToUserCommand(
    Dictionary<string, string> Queries,
    bool Merge = false) : IAppCommand<LinkIntegrationResultModel>;