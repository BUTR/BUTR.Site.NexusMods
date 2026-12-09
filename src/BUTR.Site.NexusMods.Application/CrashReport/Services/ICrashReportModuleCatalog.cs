namespace BUTR.Site.NexusMods.Application.CrashReport.Services;

/// <summary>
/// The game's own modules, which are loaded in every report and so say nothing about a crash. Registered per tenant;
/// a tenant without one has none.
/// </summary>
public interface ICrashReportModuleCatalog
{
    bool IsOfficial(string moduleId);
}
