namespace BUTR.Site.NexusMods.Application.ModuleManifests.Services;

/// <summary>
/// Process-wide limits on calls to the parsing service, shared by every job and tenant. Load alone must not fill the
/// service's queue: past it the service answers 503, which stops the run. Retries of dropped requests run one at a time.
/// Mod files, crash report ingest and the anonymous crash report diagnostics each have their own slots, so none of them
/// can take the others' share of the service.
/// </summary>
internal sealed class ParsingGate
{
    public SemaphoreSlim Requests { get; }

    public SemaphoreSlim CrashReports { get; }

    public SemaphoreSlim Diagnostics { get; }

    public SemaphoreSlim Retries { get; } = new(1, 1);

    public ParsingGate(int maxConcurrentRequests, int maxConcurrentCrashReports = 2, int maxConcurrentDiagnostics = 2)
    {
        Requests = new SemaphoreSlim(maxConcurrentRequests, maxConcurrentRequests);
        CrashReports = new SemaphoreSlim(maxConcurrentCrashReports, maxConcurrentCrashReports);
        Diagnostics = new SemaphoreSlim(maxConcurrentDiagnostics, maxConcurrentDiagnostics);
    }
}
