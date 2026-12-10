namespace BUTR.Site.NexusMods.Application.Shared.Models;

public sealed record AppUserProfileData
{
    public required string? Username { get; init; }
    public required string? Email { get; init; }
    public required bool EmailConfirmed { get; init; }
}