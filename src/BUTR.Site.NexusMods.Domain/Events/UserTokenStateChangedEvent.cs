using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Events;

/// <summary>Raised when a user's token-relevant state changed (metadata version bumped or tokens revoked), so the
/// cached token state can be evicted post-commit.</summary>
public record UserTokenStateChangedEvent(AppUserId UserId) : IAppEvent;