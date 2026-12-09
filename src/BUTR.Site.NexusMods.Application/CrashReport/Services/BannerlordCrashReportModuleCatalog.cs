namespace BUTR.Site.NexusMods.Application.CrashReport.Services;

// Module ids, not manifests' IsOfficial: some mods declare themselves official.
internal sealed class BannerlordCrashReportModuleCatalog : ICrashReportModuleCatalog
{
    private static readonly HashSet<string> Official = new(StringComparer.OrdinalIgnoreCase)
    {
        "Native", "SandBox", "SandBoxCore", "StoryMode", "CustomBattle", "BirthAndDeath", "Multiplayer", "NavalDLC", "FastMode",
    };

    public bool IsOfficial(string moduleId) => Official.Contains(moduleId);
}
