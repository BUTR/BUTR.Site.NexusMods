using BUTR.Site.NexusMods.Application.GOG.Models;
using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.GOG.Queries.GetGOGUserInfo;

public sealed record GetGOGUserInfoQuery
    : IAppQuery<GOGUserInfoModel>;