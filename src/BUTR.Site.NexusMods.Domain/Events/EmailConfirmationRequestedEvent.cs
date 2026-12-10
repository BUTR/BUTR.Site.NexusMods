using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Events;

/// <summary>Raised when a confirmation token is minted for a user's email (on change or resend). Carries no address
/// or token: the confirmation email is queued and sent with the user's values at delivery time.</summary>
public record EmailConfirmationRequestedEvent(AppUserId UserId) : IAppEvent;
