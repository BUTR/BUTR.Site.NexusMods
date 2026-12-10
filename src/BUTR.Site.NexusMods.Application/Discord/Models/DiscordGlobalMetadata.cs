using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Application.Discord.Models;

internal sealed record DiscordGlobalMetadata(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("type")] DiscordGlobalMetadataType Type);