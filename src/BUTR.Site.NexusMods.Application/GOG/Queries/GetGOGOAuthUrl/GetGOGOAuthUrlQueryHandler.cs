using BUTR.Site.NexusMods.Application.GOG.HttpClients;
using BUTR.Site.NexusMods.Application.GOG.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.GOG.Queries.GetGOGOAuthUrl;

internal sealed class GetGOGOAuthUrlQueryHandler(
    IGOGAuthClient gogAuthClient) : IAppQueryHandler<GetGOGOAuthUrlQuery, GOGOAuthUrlModel?>
{
    public ValueTask<Result<GOGOAuthUrlModel?>> Handle(GetGOGOAuthUrlQuery query, CancellationToken ct)
    {
        return ValueTask.FromResult<Result<GOGOAuthUrlModel?>>(new GOGOAuthUrlModel(gogAuthClient.GetOAuth2Url()));
    }
}