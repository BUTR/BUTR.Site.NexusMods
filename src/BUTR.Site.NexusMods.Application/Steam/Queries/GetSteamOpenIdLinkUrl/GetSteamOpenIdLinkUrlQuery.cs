using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Steam.Models;

namespace BUTR.Site.NexusMods.Application.Steam.Queries.GetSteamOpenIdLinkUrl;

public sealed record GetSteamOpenIdLinkUrlQuery
    : IAppQuery<SteamOpenIdUrlModel>;
