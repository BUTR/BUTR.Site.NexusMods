using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Application.Steam.Models;
using BUTR.Site.NexusMods.Application.Steam.Options;
using BUTR.Site.NexusMods.Application.Steam.Services;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.Extensions.Options;

namespace BUTR.Site.NexusMods.Application.Steam.Queries.GetSteamOpenIdLinkUrl;

internal sealed class GetSteamOpenIdLinkUrlQueryHandler(
    ICurrentUserService currentUserService,
    ISteamLinkNonceStore linkNonceStore,
    IOptionsSnapshot<SteamAPIOptions> options) : IAppQueryHandler<GetSteamOpenIdLinkUrlQuery, SteamOpenIdUrlModel>
{
    public ValueTask<Result<SteamOpenIdUrlModel?>> Handle(GetSteamOpenIdLinkUrlQuery query, CancellationToken cancellationToken)
    {
        var nonce = linkNonceStore.Issue(currentUserService.UserId);
        return ValueTask.FromResult<Result<SteamOpenIdUrlModel?>>(new SteamOpenIdUrlModel(SteamOpenId.BuildLoginUrl(options.Value, nonce)));
    }
}
