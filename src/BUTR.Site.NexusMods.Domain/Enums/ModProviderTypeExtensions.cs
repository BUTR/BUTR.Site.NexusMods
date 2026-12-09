namespace BUTR.Site.NexusMods.Domain.Enums;

public static class ModProviderTypeExtensions
{
    public static bool AllowsMultiplePerMod(this ModProviderType provider) => provider == ModProviderType.SteamWorkshopItem;

    // IntegrationType.None = the provider has no linked-account integration.
    public static IntegrationType ToIntegrationType(this ModProviderType provider) => provider switch
    {
        ModProviderType.NexusModsMod => IntegrationType.NexusMods,
        ModProviderType.SteamWorkshopItem => IntegrationType.Steam,
        ModProviderType.GitHubRepository => IntegrationType.GitHub,
        _ => IntegrationType.None,
    };
}