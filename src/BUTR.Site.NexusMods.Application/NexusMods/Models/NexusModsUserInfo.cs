using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.NexusMods.Models;

public sealed record NexusModsUserInfo(
    NexusModsUserId UserId,
    NexusModsUserName Name,
    NexusModsUserEMail EMail,
    string? AvatarUrl,
    string[] MembershipRoles);