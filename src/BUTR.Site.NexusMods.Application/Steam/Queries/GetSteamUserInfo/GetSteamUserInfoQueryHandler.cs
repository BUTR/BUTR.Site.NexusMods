using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Application.Steam.HttpClients;
using BUTR.Site.NexusMods.Application.Steam.Models;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.Steam.Queries.GetSteamUserInfo;

internal sealed class GetSteamUserInfoQueryHandler(
    ICurrentUserService userService,
    ISteamAPIClient steamAPIClient) : IAppQueryHandler<GetSteamUserInfoQuery, SteamUserInfoModel>
{
    public async ValueTask<Result<SteamUserInfoModel?>> Handle(GetSteamUserInfoQuery query, CancellationToken ct)
    {
        var steamUserId = userService.SteamUserId;
        if (steamUserId is null)
            return new AccessDeniedException("User does not have a linked Steam account!");

        return await steamAPIClient.GetUserInfoAsync(steamUserId.Value, ct)
            .OrThrowFailureAsync("Failed to get user info!");
    }
}