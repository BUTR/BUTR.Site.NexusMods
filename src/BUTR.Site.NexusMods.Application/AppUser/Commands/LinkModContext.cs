using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands;

internal readonly record struct LinkModContext(TenantId Tenant, AppUserId CallerUserId, AppUserId TargetUserId, ApplicationRole Role);