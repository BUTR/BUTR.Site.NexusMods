using BUTR.Site.NexusMods.Application.Steam.Options;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;

namespace BUTR.Site.NexusMods.Application.Steam;

internal static class SteamOpenId
{
    public const string LinkNonceParameter = "link";

    public static string BuildLoginUrl(SteamAPIOptions options, string? linkNonce = null)
    {
        var returnTo = linkNonce is null
            ? options.RedirectUri
            : QueryHelpers.AddQueryString(options.RedirectUri, LinkNonceParameter, linkNonce);

        var queryString = QueryString.Create(new Dictionary<string, string?>
        {
            ["openid.ns"] = "http://specs.openid.net/auth/2.0",
            ["openid.mode"] = "checkid_setup",
            ["openid.return_to"] = returnTo,
            ["openid.realm"] = options.Realm,
            ["openid.identity"] = "http://specs.openid.net/auth/2.0/identifier_select",
            ["openid.claimed_id"] = "http://specs.openid.net/auth/2.0/identifier_select",
        });
        return new UriBuilder("https://steamcommunity.com/openid/login")
        {
            Query = queryString.ToUriComponent(),
        }.ToString();
    }
}
