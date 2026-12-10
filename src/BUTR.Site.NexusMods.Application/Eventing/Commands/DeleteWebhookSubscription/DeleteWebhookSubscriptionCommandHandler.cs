using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.DeleteWebhookSubscription;

internal sealed class DeleteWebhookSubscriptionCommandHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<DeleteWebhookSubscriptionCommand>
{
    public async ValueTask<Result> Handle(DeleteWebhookSubscriptionCommand command, CancellationToken ct)
    {
        var userId = userService.UserId;
        var subscriptionId = command.SubscriptionId;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var removed = await unitOfWrite.RemoveWhereAsync<WebhookSubscriptionEntity>(x => x.SubscriptionId == subscriptionId && x.UserId == userId, ct);
        if (removed == 0)
            return new NotFoundException("Webhook subscription not found.");

        return Result.Success();
    }
}