using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

using System.Diagnostics.CodeAnalysis;

namespace BUTR.Site.NexusMods.Domain.Entities;

/// <summary>
/// Building block
/// </summary>
public sealed partial class TenantEntity : IEntity
{
    [IsIdentity]
    public required TenantId Id { get; init; }

    public required string Name { get; init; }
}