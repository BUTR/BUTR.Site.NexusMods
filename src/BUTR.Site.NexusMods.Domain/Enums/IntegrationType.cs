namespace BUTR.Site.NexusMods.Domain.Enums;

public enum IntegrationType
{
    None,
    NexusMods,
    Discord,
    GOG,
    Steam,
    GitHub,
}

public static class IntegrationTypeExtensions
{
    public static bool IsLoginCapable(this IntegrationType type) => type is IntegrationType.NexusMods or IntegrationType.Steam;

    public static string DisplayName(this IntegrationType type) => type switch
    {
        IntegrationType.NexusMods => "Nexus Mods",
        IntegrationType.Discord => "Discord",
        IntegrationType.GOG => "GOG",
        IntegrationType.Steam => "Steam",
        IntegrationType.GitHub => "GitHub",
        _ => type.ToString(),
    };
}