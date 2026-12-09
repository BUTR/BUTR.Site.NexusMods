using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Eventing.Options;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using NodaTime;
using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.CleanupEventing;

internal sealed class CleanupEventingCommandHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    IOptions<EventingOptions> options,
    TimeProvider timeProvider) : IAppCommandHandler<CleanupEventingCommand, int>
{
    public async ValueTask<Result<int>> Handle(CleanupEventingCommand command, CancellationToken ct)
    {
        var opts = options.Value;
        var now = timeProvider.GetCurrentInstant();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var deleted = 0;

        var succeededCutoff = now - Duration.FromDays(opts.SucceededRetentionDays);
        deleted += await unitOfWrite.Query<WebhookDeliveryEntity>()
            .Where(x => x.Status == DeliveryStatus.Sent && x.CreatedAt < succeededCutoff)
            .ExecuteDeleteAsync(ct);

        var deadCutoff = now - Duration.FromDays(opts.DeadRetentionDays);
        deleted += await unitOfWrite.Query<WebhookDeliveryEntity>()
            .Where(x => x.Status == DeliveryStatus.Dead && x.CreatedAt < deadCutoff)
            .ExecuteDeleteAsync(ct);

        var eventCutoff = now - Duration.FromDays(opts.EventRetentionDays);
        deleted += await unitOfWrite.Query<EventLogEntity>()
            .Where(x => x.OccurredAt < eventCutoff)
            .ExecuteDeleteAsync(ct);

        return deleted;
    }
}