using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.CrashReport.HttpClients;
using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Services;
using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.Shared.Extensions;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.ProcessAllCrashReports;

internal sealed class ProcessAllCrashReportsCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory,
    ICrashReportBatchedHandler crashReportBatchedHandler,
    ICrashReporterClient crashReporterClient,
    TimeProvider timeProvider,
    ILogger<ProcessAllCrashReportsCommandHandler> logger) : IAppCommandHandler<ProcessAllCrashReportsCommand, int>
{
    public async ValueTask<Result<int>> Handle(ProcessAllCrashReportsCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        var processed = 0;
        try
        {
            await foreach (var filenameBatch in crashReporterClient.GetAllFilenamesAsync(tenant, ct).ChunkAsync(10000, ct: ct))
            {
                var unknown = await FilterUnknownFileIdsAsync(tenant, [.. filenameBatch], ct);
                if (unknown.Length == 0) continue;

                await foreach (var batch in crashReporterClient.GetCrashReportMetadatasAsync(tenant, unknown, ct).OfType<CrashReportFileMetadata>().ChunkAsync(1000, ct: ct))
                {
                    processed += await crashReportBatchedHandler.HandleBatchAsync(batch, ct);
                }
            }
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

    private async Task<CrashReportFileId[]> FilterUnknownFileIdsAsync(TenantId tenant, CrashReportFileId[] fileIds, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(tenant);

        var known = new HashSet<CrashReportFileId>();
        await foreach (var fileId in unitOfRead.Query<CrashReportToFileIdEntity>().Where(x => fileIds.Contains(x.FileId)).Select(x => x.FileId).AsAsyncEnumerable().WithCancellation(ct))
            known.Add(fileId);
        var now = timeProvider.GetCurrentInstant();
        await foreach (var row in unitOfRead.Query<CrashReportProcessedFileEntity>()
                           .Where(x => fileIds.Contains(x.FileId))
                           .Select(x => new { x.FileId, x.Status, x.AttemptCount, x.ProcessedAt }).AsAsyncEnumerable().WithCancellation(ct))
        {
            if (!CrashReportProcessedFileEntity.IsRetryDue(row.Status, row.AttemptCount, row.ProcessedAt, now))
                known.Add(row.FileId);
        }

        return known.Count == 0 ? fileIds : fileIds.Where(x => !known.Contains(x)).ToArray();
    }
}