using BUTR.Site.NexusMods.Application.AppUser.Commands.DeliverPendingEmailConfirmations;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Events;
using BUTR.Site.NexusMods.Domain.Primitives;

using NodaTime;

namespace BUTR.Site.NexusMods.Server.Tests.Notifications;

public sealed class EmailConfirmationDeliveryTests
{
    private static readonly Instant Now = Instant.FromUtc(2026, 12, 7, 12, 0);

    [Fact]
    public void ChangingTheEmail_RaisesAnEventWithoutTheToken()
    {
        var user = AppUserEntity.Register(Now, email: "user@example.com");

        var evt = Assert.IsType<EmailConfirmationRequestedEvent>(Assert.Single(user.DomainEvents));
        Assert.Equal(user.Id, evt.UserId);
    }

    [Fact]
    public void PendingConfirmation_IsSent()
    {
        var user = AppUserEntity.Register(Now, email: "user@example.com");

        Assert.Null(DeliverPendingEmailConfirmationsCommandHandler.SkipReason(user, Now + Duration.FromHours(23)));
    }

    [Fact]
    public void MissingConfirmedOrExpired_IsSkipped()
    {
        var confirmed = AppUserEntity.Register(Now, email: "user@example.com");
        confirmed.ConfirmEmail(confirmed.EmailConfirmationToken!, Now);
        var expired = AppUserEntity.Register(Now, email: "user@example.com");
        var withoutEmail = AppUserEntity.Register(Now);

        Assert.NotNull(DeliverPendingEmailConfirmationsCommandHandler.SkipReason(null, Now));
        Assert.NotNull(DeliverPendingEmailConfirmationsCommandHandler.SkipReason(confirmed, Now));
        Assert.NotNull(DeliverPendingEmailConfirmationsCommandHandler.SkipReason(expired, Now + Duration.FromHours(25)));
        Assert.NotNull(DeliverPendingEmailConfirmationsCommandHandler.SkipReason(withoutEmail, Now));
    }

    [Fact]
    public void Failure_IsRetried_UntilTheLastAttempt()
    {
        var first = EmailConfirmationDeliveryEntity.Create(AppUserId.From(Guid.NewGuid()), Now);
        OutboxDelivery.Fail(first, "smtp down", Now);

        var last = EmailConfirmationDeliveryEntity.Create(AppUserId.From(Guid.NewGuid()), Now);
        for (var i = 0; i < OutboxDelivery.MaxAttempts - 1; i++)
            last.MarkFailed(Now, "smtp down", Now);
        OutboxDelivery.Fail(last, "smtp down", Now);

        Assert.Equal(DeliveryStatus.Pending, first.Status);
        Assert.Equal(Now + Duration.FromMinutes(1), first.NextAttemptAt);
        Assert.Equal(DeliveryStatus.Dead, last.Status);
    }
}
