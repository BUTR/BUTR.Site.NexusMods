using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Domain.Entities;

public sealed partial class CrashReportToExceptionTypeEntity : ITenantEntity, IRequiresBuildingBlocks
{
    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required CrashReportId CrashReportId { get; init; }

    [IsIdentity]
    public required int OrderIndex { get; init; }

    public required ExceptionTypeId ExceptionTypeId { get; init; }

    public required ModuleId? InvolvedModuleId { get; init; }

    public CrashReportEntity? CrashReport { get; init; }
    public required ExceptionTypeEntity ExceptionType { get; init; }
    public required ModuleEntity? InvolvedModule { get; init; }

    public void CollectRequiredBuildingBlocks(IBuildingBlockCollector collector)
    {
        collector.Require(ExceptionType ?? ExceptionTypeEntity.Create(TenantId, ExceptionTypeId));
        if (InvolvedModule is { } involvedModule)
            collector.Require(involvedModule);
        else if (InvolvedModuleId is { } involvedModuleId)
            collector.Require(ModuleEntity.Create(TenantId, involvedModuleId));
    }
}