using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Shared.Models;

public sealed record TenantRoleModel(TenantId Tenant, ApplicationRole Role);