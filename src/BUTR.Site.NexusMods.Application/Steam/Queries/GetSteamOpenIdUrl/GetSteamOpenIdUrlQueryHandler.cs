using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Steam.Models;
using BUTR.Site.NexusMods.Application.Steam.Options;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.Extensions.Options;

namespace BUTR.Site.NexusMods.Application.Steam.Queries.GetSteamOpenIdUrl;

internal sealed class GetSteamOpenIdUrlQueryHandler(
    IOptionsSnapshot<SteamAPIOptions> options) : IAppQueryHandler<GetSteamOpenIdUrlQuery, SteamOpenIdUrlModel>
{
    public ValueTask<Result<SteamOpenIdUrlModel?>> Handle(GetSteamOpenIdUrlQuery query, CancellationToken cancellationToken) =>
        ValueTask.FromResult<Result<SteamOpenIdUrlModel?>>(new SteamOpenIdUrlModel(SteamOpenId.BuildLoginUrl(options.Value)));
}
