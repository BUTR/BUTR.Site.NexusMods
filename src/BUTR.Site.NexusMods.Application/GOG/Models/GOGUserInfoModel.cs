using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Application.GOG.Models;

public sealed record GOGUserInfoModel(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("username")] string Username);