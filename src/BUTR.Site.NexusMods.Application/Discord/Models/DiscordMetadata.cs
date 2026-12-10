using BUTR.Site.NexusMods.Shared.Helpers;

using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Application.Discord.Models;

internal sealed record DiscordMetadata(
    [property: JsonPropertyName(DiscordConstants.BUTRModAuthor)] int IsModAuthor,
    [property: JsonPropertyName(DiscordConstants.BUTRModerator)] int IsModerator,
    [property: JsonPropertyName(DiscordConstants.BUTRAdministrator)] int IsAdministrator,
    [property: JsonPropertyName(DiscordConstants.BUTRLinkedMods)] int LinkedMods);