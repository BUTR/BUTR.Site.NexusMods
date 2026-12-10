using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class CrashReportToFileIdEntity : ITenantEntity
{
    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required CrashReportId CrashReportId { get; init; }

    [IsIdentity]
    public required CrashReportFileId FileId { get; init; }

    public CrashReportEntity? CrashReport { get; init; }
}