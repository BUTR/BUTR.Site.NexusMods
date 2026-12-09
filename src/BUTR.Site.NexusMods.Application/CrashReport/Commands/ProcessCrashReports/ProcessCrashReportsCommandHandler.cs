using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.CrashReport.HttpClients;
using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Services;
using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.Shared.Extensions;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.Extensions.Logging;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.ProcessCrashReports;

internal sealed class ProcessCrashReportsCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICrashReportBatchedHandler crashReportBatchedHandler,
    ICrashReporterClient crashReporterClient,
    ILogger<ProcessCrashReportsCommandHandler> logger) : IAppCommandHandler<ProcessCrashReportsCommand, int>
{
    public async ValueTask<Result<int>> Handle(ProcessCrashReportsCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        var processed = 0;
        try
        {
            await foreach (var batch in crashReporterClient.GetNewCrashReportMetadatasAsync(tenant, DateTime.UtcNow.AddDays(-15), ct).OfType<CrashReportFileMetadata>().ChunkAsync(10, ct: ct))
                processed += await crashReportBatchedHandler.HandleBatchAsync(batch, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            logger.LogError(e, "Crash report processing stopped after {Processed} reports", processed);
            // The parsing service being down is the outage to report, not the socket error under it.
            var reason = e is ParsingUnavailableException ? e.Message : e.GetBaseException().Message;
            return new FailureException($"Stopped after {processed} reports: {reason}");
        }
        return processed;
    }
}