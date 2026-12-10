using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

using System.Diagnostics.CodeAnalysis;

namespace BUTR.Site.NexusMods.Domain.Entities;

/// <summary>
/// Building block
/// </summary>
public sealed partial class ExceptionTypeEntity : ITenantEntity
{
    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required ExceptionTypeId ExceptionTypeId { get; init; }

    private ExceptionTypeEntity() { }
    [SetsRequiredMembers]
    private ExceptionTypeEntity(TenantId tenant, ExceptionTypeId exceptionTypeId) : this() => (TenantId, ExceptionTypeId) = (tenant, exceptionTypeId);

    public static ExceptionTypeEntity Create(TenantId tenant, ExceptionTypeId exceptionTypeId) => new(tenant, exceptionTypeId);
}