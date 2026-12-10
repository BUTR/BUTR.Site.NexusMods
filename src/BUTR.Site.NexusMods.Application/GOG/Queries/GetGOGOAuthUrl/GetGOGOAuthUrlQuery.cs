using BUTR.Site.NexusMods.Application.GOG.Models;
using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.GOG.Queries.GetGOGOAuthUrl;

public sealed record GetGOGOAuthUrlQuery
    : IAppQuery<GOGOAuthUrlModel>;