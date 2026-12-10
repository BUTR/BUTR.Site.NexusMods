using BUTR.Site.NexusMods.Domain.Entities;

namespace BUTR.Site.NexusMods.Domain.Events;

public record CrashReportCreatedEvent(CrashReportEntity Entity) : IAppEvent;