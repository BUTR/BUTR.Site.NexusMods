using BUTR.Site.NexusMods.Application.Steam.HttpClients;
using BUTR.Site.NexusMods.Application.Steam.Options;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Shared.Helpers;

using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

using System.Text.RegularExpressions;

namespace BUTR.Site.NexusMods.Application.Steam.Services;

[ScopedService<ISteamOwnershipService>]
internal sealed partial class SteamOwnershipService(
    ISteamCommunityClient steamCommunityClient,
    ISteamAPIClient steamAPIClient,
    ISteamLinkNonceStore linkNonceStore,
    IOptionsSnapshot<SteamAPIOptions> options) : ISteamOwnershipService
{
    private const string OpEndpoint = "https://steamcommunity.com/openid/login";

    // check_authentication only vouches for the fields listed in openid.signed.
    private static readonly string[] RequiredSignedFields = ["op_endpoint", "claimed_id", "identity", "return_to", "response_nonce"];

    [GeneratedRegex(@"^https://steamcommunity\.com/openid/id/\d{17}$", RegexOptions.CultureInvariant)]
    private static partial Regex ClaimedIdRegex();

    public async Task<(DomainException? Error, SteamUserId? SteamUserId)> ConfirmIdentityAsync(Dictionary<string, string> queries, CancellationToken ct)
    {
        if (ValidateAssertion(queries, out _) is { } error)
            return (error, null);

        return await ConfirmWithSteamAsync(queries, ct);
    }

    public async Task<(DomainException? Error, SteamUserId? SteamUserId)> ConfirmLinkIdentityAsync(Dictionary<string, string> queries, AppUserId userId, CancellationToken ct)
    {
        if (ValidateAssertion(queries, out var returnTo) is { } error)
            return (error, null);

        var nonce = QueryHelpers.ParseQuery(returnTo!.Query).TryGetValue(SteamOpenId.LinkNonceParameter, out var value) ? value.ToString() : null;
        if (!linkNonceStore.Consume(nonce, userId))
            return (new FailureException("This Steam link was not started from your account, or it has expired. Start the link again from your Profile."), null);

        return await ConfirmWithSteamAsync(queries, ct);
    }

    private async Task<(DomainException? Error, SteamUserId? SteamUserId)> ConfirmWithSteamAsync(Dictionary<string, string> queries, CancellationToken ct)
    {
        if (!SteamUserId.TryParse(queries, out var steamUserId))
            return (new FailureException("Failed to parse Steam User ID from query string!"), null);

        if (!await steamCommunityClient.ConfirmIdentityAsync(queries, ct))
            return (new FailureException("Failed to confirm Steam identity!"), null);

        return (null, steamUserId);
    }

    // Binds the assertion to this site: without the return_to check, an assertion made for any other relying party is accepted.
    private DomainException? ValidateAssertion(Dictionary<string, string> queries, out Uri? returnTo)
    {
        returnTo = null;
        var invalid = new FailureException("Invalid Steam OpenID response!");

        if (Get(queries, "openid.mode") != "id_res" || Get(queries, "openid.op_endpoint") != OpEndpoint)
            return invalid;

        var claimedId = Get(queries, "openid.claimed_id");
        if (claimedId is null || claimedId != Get(queries, "openid.identity") || !ClaimedIdRegex().IsMatch(claimedId))
            return invalid;

        var signed = Get(queries, "openid.signed")?.Split(',') ?? [];
        if (RequiredSignedFields.Any(x => !signed.Contains(x, StringComparer.Ordinal)))
            return invalid;

        if (!Uri.TryCreate(Get(queries, "openid.return_to"), UriKind.Absolute, out var actual)
            || !Uri.TryCreate(options.Value.RedirectUri, UriKind.Absolute, out var expected)
            || !string.Equals(actual.GetLeftPart(UriPartial.Path), expected.GetLeftPart(UriPartial.Path), StringComparison.Ordinal))
            return invalid;

        returnTo = actual;
        return null;
    }

    private static string? Get(Dictionary<string, string> queries, string key) => queries.TryGetValue(key, out var value) ? value : null;

    public async Task<TenantId[]> GetOwnedTenantsAsync(Dictionary<string, string> openIdMetadata, CancellationToken ct)
    {
        if (!SteamUserId.TryParse(openIdMetadata, out var steamUserId))
            return [];

        var list = new List<TenantId>();
        foreach (var (tenant, appIds) in TenantId.Values.Select(x => (x, TenantUtils.FromTenantToSteamAppIds(x))))
        {
            foreach (var appId in appIds)
            {
                var ownsTenant = await steamAPIClient.IsOwningGameAsync(steamUserId, appId, ct);
                if (!ownsTenant) continue;

                list.Add(tenant);
                break;
            }
        }
        return list.ToArray();
    }
}
