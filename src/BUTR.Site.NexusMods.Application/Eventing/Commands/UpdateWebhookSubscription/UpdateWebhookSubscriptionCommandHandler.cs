using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Eventing.Commands.CreateWebhookSubscription;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

using System;

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.UpdateWebhookSubscription;

internal sealed class UpdateWebhookSubscriptionCommandHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider) : IAppCommandHandler<UpdateWebhookSubscriptionCommand>
{
    public async ValueTask<Result> Handle(UpdateWebhookSubscriptionCommand command, CancellationToken ct)
    {
        var userId = userService.UserId;
        var now = timeProvider.GetCurrentInstant();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var subscription = await unitOfWrite.Query<WebhookSubscriptionEntity>()
            .FirstOrDefaultAsync(x => x.SubscriptionId == command.SubscriptionId && x.UserId == userId, ct);
        if (subscription is null)
            return new NotFoundException("Webhook subscription not found.");

        subscription.Update(WebhookRules.NormalizeName(command.Name), WebhookRules.NormalizeUrl(command.Url), command.EventTypes ?? Array.Empty<string>(), command.Enabled, now);
        await unitOfWrite.SaveChangesAsync(ct);

        return Result.Success();
    }
}