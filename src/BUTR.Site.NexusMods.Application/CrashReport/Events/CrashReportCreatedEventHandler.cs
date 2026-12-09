using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Events;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Events;

namespace BUTR.Site.NexusMods.Application.CrashReport.Events;

[ScopedService<IBeforeCommitAppEventHandler<CrashReportCreatedEvent>>]
internal sealed class CrashReportCreatedEventHandler : IBeforeCommitAppEventHandler<CrashReportCreatedEvent>
{
    public async ValueTask Handle(CrashReportCreatedEvent evt, CancellationToken ct)
    {
        var unitOfWrite = evt.GetUnitOfWrite();
        var searchEntity = CrashReportSearchEntity.Create(evt.Entity);

        await unitOfWrite.AddOrIgnoreAsync(searchEntity, ct);
        if (searchEntity.InvolvedModules.Count > 0)
            await unitOfWrite.AddOrIgnoreRangeAsync(searchEntity.InvolvedModules, ct);

        await CrashReportGroupSearch.MergeAsync(unitOfWrite, [searchEntity], ct);
    }
}