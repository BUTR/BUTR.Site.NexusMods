using BUTR.Site.NexusMods.Application.Discord.HttpClients;
using BUTR.Site.NexusMods.Application.Discord.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.Discord.Queries.GetDiscordOAuthUrl;

internal sealed class GetDiscordOAuthUrlQueryHandler(
    IDiscordClient discordClient) : IAppQueryHandler<GetDiscordOAuthUrlQuery, DiscordOAuthUrlModel?>
{
    public ValueTask<Result<DiscordOAuthUrlModel?>> Handle(GetDiscordOAuthUrlQuery query, CancellationToken ct)
    {
        var (url, state) = discordClient.GetOAuthUrl();
        return ValueTask.FromResult<Result<DiscordOAuthUrlModel?>>(new DiscordOAuthUrlModel(url, state));
    }
}