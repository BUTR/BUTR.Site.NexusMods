using BUTR.Site.NexusMods.Domain.Attributes;
using BUTR.Site.NexusMods.Domain.Primitives;

using System.Diagnostics.CodeAnalysis;

namespace BUTR.Site.NexusMods.Domain.Entities;

/// <summary>
/// Building block
/// </summary>
public sealed partial class ModuleEntity : ITenantEntity
{
    [IsIdentity]
    public required TenantId TenantId { get; init; }

    [IsIdentity]
    public required ModuleId ModuleId { get; init; }
    private readonly List<AppUserLinkedModuleEntity> _linkedUsers = [];
    public IReadOnlyCollection<AppUserLinkedModuleEntity> LinkedUsers => _linkedUsers;

    private readonly List<ModLinkedModuleEntity> _linkedMods = [];
    public IReadOnlyCollection<ModLinkedModuleEntity> LinkedMods => _linkedMods;


    private ModuleEntity() { }
    [SetsRequiredMembers]
    private ModuleEntity(TenantId tenant, ModuleId moduleId) : this() => (TenantId, ModuleId) = (tenant, moduleId);

    public static ModuleEntity Create(TenantId tenant, ModuleId moduleId) => new(tenant, moduleId);
}