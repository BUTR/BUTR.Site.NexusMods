using BUTR.Site.NexusMods.Application.Shared.Models;

namespace BUTR.Site.NexusMods.Application.Authentication.Models;

public sealed record TokenResponse(string Token, ProfileModel Profile);