namespace BUTR.Site.NexusMods.Domain.Enums;

/// <summary>
/// How a provider listing was attached to its internal mod.
/// </summary>
public enum ModListingLinkType
{
    ByStaff = 1,

    ByAPIConfirmation = 3,

    // Created by the scanner crawl, no user involved
    BySystem = 4,
}