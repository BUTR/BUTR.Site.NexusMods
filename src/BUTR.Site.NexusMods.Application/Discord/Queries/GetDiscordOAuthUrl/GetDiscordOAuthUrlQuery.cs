using BUTR.Site.NexusMods.Application.Discord.Models;
using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.Discord.Queries.GetDiscordOAuthUrl;

public sealed record GetDiscordOAuthUrlQuery
    : IAppQuery<DiscordOAuthUrlModel>;