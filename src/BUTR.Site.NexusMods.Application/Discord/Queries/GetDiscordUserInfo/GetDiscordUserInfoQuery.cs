using BUTR.Site.NexusMods.Application.Discord.Models;
using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.Discord.Queries.GetDiscordUserInfo;

public sealed record GetDiscordUserInfoQuery
    : IAppQuery<DiscordUserInfoModel>;