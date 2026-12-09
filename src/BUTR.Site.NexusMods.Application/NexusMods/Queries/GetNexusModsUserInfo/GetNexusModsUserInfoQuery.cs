using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.NexusMods.Queries.GetNexusModsUserInfo;

public sealed record GetNexusModsUserInfoQuery
    : IAppQuery<NexusModsUserInfoModel>;