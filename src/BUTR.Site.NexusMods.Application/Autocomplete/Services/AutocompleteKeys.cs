namespace BUTR.Site.NexusMods.Application.Autocomplete.Services;

/// <summary>
/// Names of autocomplete sets whose values are computed rather than read from a single entity property, so
/// <c>GenerateName</c> cannot derive them. Keep the shape consistent with the generated names
/// (<c>EntityName.PropertyName</c>); the values share one table, keyed by this string.
/// </summary>
internal static class AutocompleteKeys
{
    /// <summary>
    /// <c>ModuleId@Version</c> for every involved module version seen in a crash report, the same set the
    /// crash-report <c>Module</c> filter matches. The '@' anchors the module id exactly (so
    /// <c>Bannerlord.ButterLib@</c> cannot match <c>Bannerlord.ButterLib.HotKeys.Test</c>), and every
    /// suggestion is a pair that occurs in a report rather than a module crossed with another module's version.
    /// </summary>
    public const string CrashReportModuleIdVersionPair = "CrashReportToModuleEntity.ModuleIdVersionPair";
}