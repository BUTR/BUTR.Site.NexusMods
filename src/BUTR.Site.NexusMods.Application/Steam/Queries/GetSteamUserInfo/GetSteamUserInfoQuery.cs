using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Steam.Models;

namespace BUTR.Site.NexusMods.Application.Steam.Queries.GetSteamUserInfo;

public sealed record GetSteamUserInfoQuery
    : IAppQuery<SteamUserInfoModel>;