using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.AppUser.Services;

/// <summary>
/// The verified outcome an issued merge ticket stands for: the caller controls the login identity
/// <paramref name="IntegrationUserId"/>, which belonged to <paramref name="SourceUserId"/> at issue time.
/// Redemption re-checks that the identity has not moved since.
/// </summary>
public sealed record AccountMergeTicket(
    AppUserId TargetUserId,
    AppUserId SourceUserId,
    IntegrationType IntegrationType,
    IntegrationUserId IntegrationUserId);

/// <summary>
/// Short-lived, single-use authorizations to merge one account into another.
/// </summary>
/// <remarks>
/// Provider verification is one-shot (Steam burns the OpenID nonce in <c>check_authentication</c>, OAuth codes
/// are single-use), so the request that discovers the conflict also spends the proof. The ticket records the
/// verified outcome rather than the assertion, so it cannot be replayed against the provider, aimed at a
/// different account, or used twice.
/// </remarks>
public interface IAccountMergeTicketStore
{
    /// <summary>
    /// Issues a ticket for merging <paramref name="sourceUserId"/> into <paramref name="targetUserId"/>.
    /// </summary>
    string Issue(AppUserId targetUserId, AppUserId sourceUserId, IntegrationType integrationType, IntegrationUserId integrationUserId);

    /// <summary>
    /// Redeems a ticket on behalf of <paramref name="callerUserId"/>, which must be the account it was
    /// issued to. Returns null when the ticket is unknown, expired, already redeemed, or issued to another
    /// account. A ticket is spent either way; the caller must not retry with it.
    /// </summary>
    AccountMergeTicket? Consume(string ticket, AppUserId callerUserId);
}