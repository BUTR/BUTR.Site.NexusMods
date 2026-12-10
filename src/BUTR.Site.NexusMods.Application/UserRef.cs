using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application;

// A staff-supplied user reference: an internal AppUserId when IntegrationType.None,
// otherwise a provider identity to resolve.
public abstract record UserRef
{
    public sealed record Site(AppUserId Id) : UserRef;
    public sealed record Integration(IntegrationType Type, IntegrationUserId UserId) : UserRef;

    public static UserRef From(IntegrationType type, string userId) => type == IntegrationType.None
        ? new Site(AppUserId.Parse(userId))
        : new Integration(type, IntegrationUserId.From(userId));
}