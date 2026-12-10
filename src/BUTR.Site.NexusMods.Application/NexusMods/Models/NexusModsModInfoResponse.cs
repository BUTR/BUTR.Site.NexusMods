using BUTR.Site.NexusMods.Domain.Primitives;

using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Application.NexusMods.Models;

public sealed record NexusModsModInfoResponse(
    string Name,
    string PictureUrl,
    NexusModsModId Id,
    string Version,
    long CreatedTimestamp,
    long UpdatedTimestamp,
    string Author,
    string UploadedBy,
    string Status,
    bool Available,
    NexusModsModInfoResponse.UserModel User
)
{
    public sealed record UserModel(
        NexusModsUserId Id,
        string Name
    );
}