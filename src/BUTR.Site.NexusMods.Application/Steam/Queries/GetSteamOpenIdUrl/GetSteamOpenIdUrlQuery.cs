using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Steam.Models;

namespace BUTR.Site.NexusMods.Application.Steam.Queries.GetSteamOpenIdUrl;

public sealed record GetSteamOpenIdUrlQuery
    : IAppQuery<SteamOpenIdUrlModel>;