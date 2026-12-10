using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.NexusMods.Models;

public sealed record NexusModsUserInfoModel
{
    public required NexusModsUserId UserId { get; init; }
    public required NexusModsUserName Name { get; init; }
    public required NexusModsUserEMail EMail { get; init; }
    public required string? AvatarUrl { get; init; }
}