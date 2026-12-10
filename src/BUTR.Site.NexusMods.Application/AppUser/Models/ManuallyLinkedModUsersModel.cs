using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.AppUser.Models;

public sealed record ManuallyLinkedModUsersModel
{
    public required ModProviderModId ModId { get; init; }
    public required AppUserModel[] NexusModsUsers { get; init; }
}