using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Models;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.UpdateUserProfile;

public sealed record UpdateUserProfileCommand(
    string? Username = null,
    string? Email = null) : IAppCommand<AppUserProfileData>;