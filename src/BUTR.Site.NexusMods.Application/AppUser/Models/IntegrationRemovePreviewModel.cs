using BUTR.Site.NexusMods.Application.Shared.Models;

namespace BUTR.Site.NexusMods.Application.AppUser.Models;

// What a disconnect (integration removed outright) takes away: the listings that leave the user's mods, and the role
// grants that are permanently lost because they key on the login identity being removed (detach preserves them;
// disconnect deletes them).
public sealed record IntegrationRemovePreviewModel
{
    public required List<IntegrationDetachPreviewModel> Listings { get; init; }
    public required List<TenantRoleModel> Roles { get; init; }
}