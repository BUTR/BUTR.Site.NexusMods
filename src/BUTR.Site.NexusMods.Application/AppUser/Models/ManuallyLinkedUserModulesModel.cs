using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.AppUser.Models;

public sealed record ManuallyLinkedUserModulesModel
{
    public required AppUserId NexusModsUserId { get; init; }
    public required string NexusModsUsername { get; init; }
    public required string[] ModuleIds { get; init; }
}