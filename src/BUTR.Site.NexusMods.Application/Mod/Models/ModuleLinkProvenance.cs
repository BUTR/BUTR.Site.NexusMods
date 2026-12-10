namespace BUTR.Site.NexusMods.Application.Mod.Models;

// How a module ended up attached to a mod, for display. Application-only presentation concept with no Domain enum.
public enum ModuleLinkProvenance
{
    Auto,
    Manual,
    Pending,
}