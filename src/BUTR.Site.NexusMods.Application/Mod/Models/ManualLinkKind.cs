namespace BUTR.Site.NexusMods.Application.Mod.Models;

// Which family a manual link belongs to. Application-only presentation concept (the Link Manager groups the three
// link tables into one list); there is no Domain enum for it, so it lives here.
public enum ManualLinkKind
{
    UserMod,
    UserModule,
    ModModule,
}