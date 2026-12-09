using BUTR.Site.NexusMods.Application.Commands;

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.DeliverPendingWebhooks;

public sealed record DeliverPendingWebhooksCommand : IAppCommand<int>;