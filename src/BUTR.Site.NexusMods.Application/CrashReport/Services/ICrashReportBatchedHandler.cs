using BUTR.Site.NexusMods.Application.CrashReport.Models;

namespace BUTR.Site.NexusMods.Application.CrashReport.Services;

internal interface ICrashReportBatchedHandler : IAsyncDisposable
{
    Task<int> HandleBatchAsync(IEnumerable<CrashReportFileMetadata> requests, CancellationToken ct);
}