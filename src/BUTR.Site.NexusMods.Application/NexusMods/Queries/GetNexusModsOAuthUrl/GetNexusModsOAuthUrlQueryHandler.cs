using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.Extensions.Caching.Memory;

namespace BUTR.Site.NexusMods.Application.NexusMods.Queries.GetNexusModsOAuthUrl;

internal sealed class GetNexusModsOAuthUrlQueryHandler(
    IMemoryCache memoryCache,
    INexusModsUserClient nexusModsUserClient) : IAppQueryHandler<GetNexusModsOAuthUrlQuery, NexusModsOAuthUrlModel?>
{
    public ValueTask<Result<NexusModsOAuthUrlModel?>> Handle(GetNexusModsOAuthUrlQuery query, CancellationToken ct)
    {
        var (url, codeVerifier, state) = nexusModsUserClient.GetOAuthUrl();
        NexusModsOAuthState.Store(memoryCache, state, codeVerifier);
        return ValueTask.FromResult<Result<NexusModsOAuthUrlModel?>>(new NexusModsOAuthUrlModel(url, state));
    }
}