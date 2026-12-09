using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Shared.Services;

internal static class CurrentUserServiceExtensions
{
    public static ApplicationRole RoleFor(this ICurrentUserService userService, TenantId tenant) => userService.Roles.GetValueOrDefault(tenant, ApplicationRole.User);

    // RoleFor reports a super administrator as a tenant administrator; role management must see the real rank.
    public static ApplicationRole GrantingRoleFor(this ICurrentUserService userService, TenantId tenant) =>
        userService.IsSuperAdmin ? ApplicationRole.SuperAdministrator : userService.RoleFor(tenant);

    // For tenant-less consumers (Discord linked roles): the strongest role held in any tenant, super administrator included.
    public static ApplicationRole HighestRole(this ICurrentUserService userService) =>
        ApplicationRole.FromPrecedence(userService.Roles.Values.Select(x => x.Precedence).DefaultIfEmpty(ApplicationRole.User.Precedence).Max());
}