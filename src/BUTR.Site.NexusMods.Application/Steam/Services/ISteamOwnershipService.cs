using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Steam.Services;

internal interface ISteamOwnershipService
{
    Task<(DomainException? Error, SteamUserId? SteamUserId)> ConfirmIdentityAsync(Dictionary<string, string> queries, CancellationToken ct);

    /// <summary>
    /// As <see cref="ConfirmIdentityAsync"/>, and also requires the link nonce issued to <paramref name="userId"/> in <c>openid.return_to</c>.
    /// </summary>
    Task<(DomainException? Error, SteamUserId? SteamUserId)> ConfirmLinkIdentityAsync(Dictionary<string, string> queries, AppUserId userId, CancellationToken ct);

    Task<TenantId[]> GetOwnedTenantsAsync(Dictionary<string, string> openIdMetadata, CancellationToken ct);
}