using BUTR.Site.NexusMods.Domain.Primitives;

using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Application.NexusMods.Models;

public sealed record NexusModsValidateResponse(
    NexusModsUserId UserId,
    NexusModsApiKey Key,
    NexusModsUserName Name,
    NexusModsUserEMail EMail,
    string ProfileUrl,
    bool IsSupporter,
    bool IsPremium
);