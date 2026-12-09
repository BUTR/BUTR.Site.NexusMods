using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.DeliverPendingEmailConfirmations;

public sealed record DeliverPendingEmailConfirmationsCommand : IAppCommand<int>;
