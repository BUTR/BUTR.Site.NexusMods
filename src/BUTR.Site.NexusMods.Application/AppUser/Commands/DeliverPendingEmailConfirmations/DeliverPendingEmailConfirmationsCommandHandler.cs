using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using NodaTime;
using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.DeliverPendingEmailConfirmations;

internal sealed class DeliverPendingEmailConfirmationsCommandHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    IEmailSender emailSender,
    IDeliveryTrigger deliveryTrigger,
    TimeProvider timeProvider,
    ILogger<DeliverPendingEmailConfirmationsCommandHandler> logger) : IAppCommandHandler<DeliverPendingEmailConfirmationsCommand, int>
{
    private const int BatchSize = 100;

    public async ValueTask<Result<int>> Handle(DeliverPendingEmailConfirmationsCommand command, CancellationToken ct)
    {
        var now = timeProvider.GetCurrentInstant();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);

        var deliveries = await unitOfWrite.Query<EmailConfirmationDeliveryEntity>()
            .Due(now, BatchSize)
            .ToListAsync(ct);

        var userIds = deliveries.Select(x => x.UserId).Distinct().ToList();
        var users = await unitOfWrite.Query<AppUserEntity>()
            .AsNoTracking()
            .Where(x => userIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, ct);

        var sent = 0;
        // One email per user: every pending request is answered by the current link.
        foreach (var requests in deliveries.GroupBy(x => x.UserId))
        {
            ct.ThrowIfCancellationRequested();

            var user = users.GetValueOrDefault(requests.Key);
            if (SkipReason(user, now) is { } reason)
            {
                foreach (var request in requests)
                    request.MarkDead(now, reason);
            }
            else
            {
                try
                {
                    await emailSender.SendEmailConfirmationAsync(user!.Email!, user.EmailConfirmationToken!, ct);
                    foreach (var request in requests)
                        request.MarkSent(now);
                    sent++;
                }
                catch (Exception e) when (!ct.IsCancellationRequested)
                {
                    logger.LogError(e, "Failed to send the email confirmation to user {UserId}", requests.Key);
                    foreach (var request in requests)
                        OutboxDelivery.Fail(request, e.Message, now);
                }
            }

            // Saved per user: a cancelled run must not re-send what already went out.
            await unitOfWrite.SaveChangesAsync(ct);
        }

        await unitOfWrite.Query<EmailConfirmationDeliveryEntity>().DeleteFinishedAsync(now - OutboxDelivery.Retention, ct);

        if (deliveries.Count == BatchSize)
            await OutboxDelivery.TriggerNextBatchAsync(deliveryTrigger, DeliveryQueue.EmailConfirmations, TenantId.None, logger, ct);

        return sent;
    }

    internal static string? SkipReason(AppUserEntity? user, Instant now) => user switch
    {
        null => "User not found.",
        _ when !user.HasPendingEmailConfirmation(now) => "No confirmation pending: confirmed, cleared or expired.",
        _ => null,
    };
}
