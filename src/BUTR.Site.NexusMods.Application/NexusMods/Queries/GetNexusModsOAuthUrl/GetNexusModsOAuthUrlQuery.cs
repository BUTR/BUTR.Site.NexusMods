using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.NexusMods.Queries.GetNexusModsOAuthUrl;

public sealed record GetNexusModsOAuthUrlQuery
    : IAppQuery<NexusModsOAuthUrlModel>;