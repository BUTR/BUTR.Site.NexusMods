using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.CrashReport.HttpClients;

internal interface ICrashReporterClient
{
    Task<byte[]?> GetCrashReportAsync(TenantId tenant, CrashReportFileId id, CancellationToken ct);
    Task<byte[]?> GetCrashReportJsonAsync(TenantId tenant, CrashReportFileId id, CancellationToken ct);
    IAsyncEnumerable<CrashReportFileId> GetAllFilenamesAsync(TenantId tenant, CancellationToken ct);
    IAsyncEnumerable<CrashReportFileMetadata> GetNewCrashReportMetadatasAsync(TenantId tenant, DateTime dateTime, CancellationToken ct);
    IAsyncEnumerable<CrashReportFileMetadata> GetCrashReportMetadatasAsync(TenantId tenant, IEnumerable<CrashReportFileId> filenames, CancellationToken ct);
}