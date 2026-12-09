using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Eventing.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

using System;

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.CreateWebhookSubscription;

internal sealed class CreateWebhookSubscriptionCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    IWebhookSecretProtector secretProtector,
    TimeProvider timeProvider) : IAppCommandHandler<CreateWebhookSubscriptionCommand, CreatedWebhookSubscriptionModel>
{
    public async ValueTask<Result<CreatedWebhookSubscriptionModel?>> Handle(CreateWebhookSubscriptionCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var now = timeProvider.GetCurrentInstant();

        var secret = string.IsNullOrEmpty(command.Secret) ? secretProtector.GenerateSecret() : command.Secret;
        var eventTypes = command.EventTypes ?? [];

        var entity = WebhookSubscriptionEntity.Create(tenant, userId, WebhookRules.NormalizeName(command.Name), WebhookRules.NormalizeUrl(command.Url), secretProtector.Protect(secret), eventTypes, now);

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var existing = await unitOfWrite.Query<WebhookSubscriptionEntity>().CountAsync(x => x.UserId == userId, ct);
        if (existing >= WebhookRules.MaxSubscriptionsPerUser)
            return new InvalidInputException($"You can have at most {WebhookRules.MaxSubscriptionsPerUser} webhook subscriptions. Delete one first.");

        unitOfWrite.Add(entity);
        await unitOfWrite.SaveChangesAsync(ct);

        return new CreatedWebhookSubscriptionModel
        {
            SubscriptionId = entity.SubscriptionId,
            Name = entity.Name,
            Url = entity.Url,
            EventTypes = eventTypes,
            Secret = secret,
        };
    }
}