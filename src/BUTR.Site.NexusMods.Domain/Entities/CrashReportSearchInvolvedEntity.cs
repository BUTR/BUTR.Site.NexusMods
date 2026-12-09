using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class CrashReportSearchInvolvedEntity : ITenantEntity
{
    [IsIdentity]
    public required CrashReportId Id { get; init; }

    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required int InvolvedIndex { get; init; }

    public required ModuleId ModuleId { get; init; }

    public ModuleVersion? ModuleVersion { get; set; }
}