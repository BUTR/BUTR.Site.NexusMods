using BUTR.Site.NexusMods.Application.CrashReport.HttpClients;
using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Options;
using BUTR.Site.NexusMods.Application.ModuleManifests;
using BUTR.Site.NexusMods.Application.ModuleManifests.Services;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Parsing.Contracts;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NodaTime.Extensions;

using System.Collections.Concurrent;

namespace BUTR.Site.NexusMods.Application.CrashReport.Services;

[ScopedService<ICrashReportBatchedHandler>]
internal sealed class CrashReportBatchedHandler : ICrashReportBatchedHandler
{
    private sealed record FilteredBatch(
        CrashReportFileMetadata[] ToDownload,
        List<CrashReportToFileIdEntity> NewLinks,
        List<CrashReportFileId> DuplicateFileIds,
        IReadOnlyDictionary<CrashReportFileId, int> PriorAttempts);

    private readonly record struct ParseResult(CrashReportEntity? CrashReport, CrashReportFileProcessStatus? Failure);

    private static readonly int ParallelCount = Math.Max(1, Environment.ProcessorCount / 2);

    private readonly ILogger _logger;
    private readonly CrashReporterOptions _options;
    private readonly IUnitOfWorkFactory _unitOfWorkFactory;
    private readonly ICrashReporterClient _client;
    private readonly IParsingClient _parsingClient;
    private readonly ITenantContextAccessor _tenantContextAccessor;
    private readonly TimeProvider _timeProvider;

    public CrashReportBatchedHandler(
        ILogger<CrashReportBatchedHandler> logger,
        IOptions<CrashReporterOptions> options,
        IUnitOfWorkFactory unitOfWorkFactory,
        ICrashReporterClient client,
        IParsingClient parsingClient,
        ITenantContextAccessor tenantContextAccessor,
        TimeProvider timeProvider)
    {
        _logger = logger;
        _options = options.Value;
        _unitOfWorkFactory = unitOfWorkFactory;
        _client = client;
        _parsingClient = parsingClient;
        _tenantContextAccessor = tenantContextAccessor;
        _timeProvider = timeProvider;
    }

    public async Task<int> HandleBatchAsync(IEnumerable<CrashReportFileMetadata> requests, CancellationToken ct)
    {
        var tenant = _tenantContextAccessor.Current;

        var batch = await FilterCrashReportsAsync(tenant, requests, ct);

        var parsedReports = new ConcurrentQueue<(CrashReportFileId FileId, CrashReportEntity CrashReport)>();
        var failures = new ConcurrentQueue<(CrashReportFileId FileId, CrashReportFileProcessStatus Status)>();

        var options = new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = ParallelCount };
        // A parsing service that is down fails every report alike: its exception ends the batch before anything is written.
        await Parallel.ForEachAsync(batch.ToDownload, options, async (metadata, ct2) =>
        {
            var result = await DownloadAndParseCrashReportAsync(tenant, metadata, ct2);
            if (result.CrashReport is { } crashReport)
                parsedReports.Enqueue((metadata.FileId, crashReport));
            else
                failures.Enqueue((metadata.FileId, result.Failure ?? CrashReportFileProcessStatus.Failed));
        });

        try
        {
            return await WriteCrashReportsToDatabaseAsync(tenant, batch, parsedReports, failures, ct);
        }
        catch (Exception e) when (e is not OperationCanceledException && parsedReports.Count > 0 && ClassifyWriteFailure(e) != WriteFailureKind.Systemic)
        {
            _logger.LogWarning(e, "Failed to write a batch of {Count} crash reports, retrying one by one", parsedReports.Count);
            return await WriteCrashReportsOneByOneAsync(tenant, batch, parsedReports, failures, ct);
        }
    }

    internal enum WriteFailureKind
    {
        /// <summary>Caused by the report's own data; the file spends a retry.</summary>
        Report,
        /// <summary>The database or the connection is failing; the run stops without spending retries.</summary>
        Systemic,
        /// <summary>Could be either; judged by whether the other reports of the batch fail the same way.</summary>
        Unknown,
    }

    internal static WriteFailureKind ClassifyWriteFailure(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case TimeoutException or IOException or System.Net.Sockets.SocketException:
                case System.Data.Common.DbException { IsTransient: true }:
                    return WriteFailureKind.Systemic;
                case System.Data.Common.DbException { SqlState: { Length: 5 } sqlState }:
                    return sqlState[..2] switch
                    {
                        // data exception, integrity constraint violation, program limit (e.g. an oversized index row)
                        "22" or "23" or "54" => WriteFailureKind.Report,
                        // connection exception, insufficient resources, operator intervention, system error
                        "08" or "53" or "57" or "58" => WriteFailureKind.Systemic,
                        _ => WriteFailureKind.Unknown,
                    };
                case System.Data.Common.DbException:
                    return WriteFailureKind.Unknown;
            }
        }
        return WriteFailureKind.Report;
    }

    /// <summary>
    /// Isolates the report that broke a batch write: the others are written individually and the offender's
    /// file is recorded as failed, so it is not retried every run while it stays in the listing window.
    /// </summary>
    private async Task<int> WriteCrashReportsOneByOneAsync(
        TenantId tenant,
        FilteredBatch batch,
        IReadOnlyCollection<(CrashReportFileId FileId, CrashReportEntity CrashReport)> parsedReports,
        IReadOnlyCollection<(CrashReportFileId FileId, CrashReportFileProcessStatus Status)> failures,
        CancellationToken ct)
    {
        var allFailures = failures.ToList();
        var duplicateFileIds = batch.DuplicateFileIds.ToList();
        var seenCrashReportIds = new HashSet<CrashReportId>();
        var duplicateReportIdByFile = new Dictionary<CrashReportFileId, CrashReportId>();
        var attemptedFileIds = new HashSet<CrashReportFileId>();
        var writtenReportIds = new HashSet<CrashReportId>();
        var unknownFailures = new List<Exception>();
        var written = 0;
        foreach (var parsed in parsedReports)
        {
            if (!seenCrashReportIds.Add(parsed.CrashReport.Id))
            {
                duplicateReportIdByFile[parsed.FileId] = parsed.CrashReport.Id;
                continue;
            }

            attemptedFileIds.Add(parsed.FileId);
            var single = batch with
            {
                NewLinks = batch.NewLinks.Where(x => x.FileId == parsed.FileId).ToList(),
                DuplicateFileIds = [],
            };
            try
            {
                written += await WriteCrashReportsToDatabaseAsync(tenant, single, [parsed], [], ct);
                writtenReportIds.Add(parsed.CrashReport.Id);
            }
            catch (Exception e) when (e is not OperationCanceledException && ClassifyWriteFailure(e) is var kind && kind != WriteFailureKind.Systemic)
            {
                _logger.LogError(e, "Failed to write crash report {CrashReportId} from {FileId}", parsed.CrashReport.Id, parsed.FileId);
                allFailures.Add((parsed.FileId, CrashReportFileProcessStatus.Failed));
                if (kind == WriteFailureKind.Unknown)
                    unknownFailures.Add(e);
            }
        }

        // Unexplained failures on every report point at the write path, not the reports: fail the run rather than
        // spend every file's retry budget.
        if (written == 0 && attemptedFileIds.Count > 1 && unknownFailures.Count == attemptedFileIds.Count)
            throw new InvalidOperationException($"All {attemptedFileIds.Count} crash reports of the batch failed to write individually.", unknownFailures[^1]);

        // A duplicate is final only once its canonical report is stored; otherwise it is retried along with it.
        foreach (var (fileId, reportId) in duplicateReportIdByFile)
        {
            if (writtenReportIds.Contains(reportId))
                duplicateFileIds.Add(fileId);
            else
                allFailures.Add((fileId, CrashReportFileProcessStatus.Failed));
        }

        var rest = batch with
        {
            NewLinks = batch.NewLinks
                .Where(x => !attemptedFileIds.Contains(x.FileId))
                .Select(x => duplicateReportIdByFile.TryGetValue(x.FileId, out var reportId) && reportId != x.CrashReportId
                    ? new CrashReportToFileIdEntity { TenantId = x.TenantId, CrashReportId = reportId, FileId = x.FileId }
                    : x)
                .Where(x => !duplicateReportIdByFile.ContainsKey(x.FileId) || writtenReportIds.Contains(x.CrashReportId))
                .ToList(),
            DuplicateFileIds = duplicateFileIds,
        };
        await WriteCrashReportsToDatabaseAsync(tenant, rest, [], allFailures, ct);
        return written;
    }

    private async Task<FilteredBatch> FilterCrashReportsAsync(TenantId tenant, IEnumerable<CrashReportFileMetadata> crashReports, CancellationToken ct)
    {
        await using var unitOfRead = _unitOfWorkFactory.CreateUnitOfRead();

        var requests = crashReports.DistinctBy(x => x.FileId).ToArray();
        var fileIds = requests.Select(x => x.FileId).ToArray();

        // A linked file was ingested, even when the report inside carries another id than the listing.
        var terminalFileIds = (await unitOfRead.Query<CrashReportToFileIdEntity>()
            .Where(x => fileIds.Contains(x.FileId))
            .Select(x => x.FileId).ToListAsync(ct)).ToHashSet();

        var processedRows = await unitOfRead.Query<CrashReportProcessedFileEntity>()
            .Where(x => fileIds.Contains(x.FileId))
            .Select(x => new { x.FileId, x.Status, x.AttemptCount, x.ProcessedAt }).ToListAsync(ct);
        var now = _timeProvider.GetCurrentInstant();
        var priorAttempts = new Dictionary<CrashReportFileId, int>();
        foreach (var row in processedRows)
        {
            priorAttempts[row.FileId] = row.AttemptCount;
            if (!CrashReportProcessedFileEntity.IsRetryDue(row.Status, row.AttemptCount, row.ProcessedAt, now))
                terminalFileIds.Add(row.FileId);
        }

        var pending = requests.Where(x => !terminalFileIds.Contains(x.FileId)).ToArray();
        // Without a listing id only the file identifies the report; the parsed id decides the row.
        var unidentified = pending.Where(x => x.CrashReportId.Value == Guid.Empty).ToArray();
        var uniqueCrashReports = pending.Where(x => x.CrashReportId.Value != Guid.Empty).DistinctBy(x => x.CrashReportId).ToArray();
        var uniqueCrashReportIds = uniqueCrashReports.Select(x => x.CrashReportId).ToArray();

        var existingCrashReportIds = await unitOfRead.Query<CrashReportEntity>()
            .Where(x => uniqueCrashReportIds.Contains(x.Id))
            .Select(x => x.Id).ToListAsync(ct);
        var missingCrashReportIds = uniqueCrashReports.ExceptBy(existingCrashReportIds, x => x.CrashReportId).Select(x => x.CrashReportId).ToHashSet();

        var dbLinks = await unitOfRead.Query<CrashReportToFileIdEntity>()
            .Where(x => uniqueCrashReportIds.Contains(x.CrashReportId))
            .Select(x => new { x.CrashReportId, x.FileId }).ToListAsync(ct);

        var linkedCrashReportIds = dbLinks.Select(x => x.CrashReportId).ToHashSet();
        var newLinks = uniqueCrashReports
            .Where(x => !linkedCrashReportIds.Contains(x.CrashReportId))
            .Concat(unidentified)
            .Select(x => new CrashReportToFileIdEntity
            {
                TenantId = tenant,
                CrashReportId = x.CrashReportId,
                FileId = x.FileId,
            })
            .ToList();

        var duplicateFileIds =
            (from db in dbLinks
             join request in uniqueCrashReports on db.CrashReportId equals request.CrashReportId
             where db.FileId != request.FileId
             select request.FileId)
            .ToList();

        var toDownload = uniqueCrashReports
            .Where(x => missingCrashReportIds.Contains(x.CrashReportId))
            .Concat(unidentified)
            .ToArray();

        return new FilteredBatch(toDownload, newLinks, duplicateFileIds, priorAttempts);
    }

    private async Task<ParseResult> DownloadAndParseCrashReportAsync(TenantId tenant, CrashReportFileMetadata metadata, CancellationToken ct)
    {
        var (fileId, _, version, date) = metadata;

        byte[]? content;
        try
        {
            // Since late 2026 the crash reporter converts legacy uploads to JSON and renders their HTML from it in a layout
            // the legacy HTML parser cannot read; older legacy reports have only the original HTML.
            content = version <= 12
                ? await _client.GetCrashReportJsonAsync(tenant, fileId, ct) ?? await _client.GetCrashReportAsync(tenant, fileId, ct)
                : await _client.GetCrashReportJsonAsync(tenant, fileId, ct);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Failed to download {FileId}", fileId);
            return new ParseResult(null, CrashReportFileProcessStatus.Failed);
        }
        if (content is null)
        {
            _logger.LogError("Failed to download {FileId}, received no content", fileId);
            return new ParseResult(null, CrashReportFileProcessStatus.Failed);
        }

        var url = CrashReportUrl.From(new Uri(new Uri(_options.Endpoint), tenant == TenantId.Bannerlord ? $"{fileId}" : $"{tenant}/{fileId}"));

        CrashReportParseResponse response;
        try
        {
            response = await _parsingClient.ParseCrashReportAsync(version, content, CrashReportParseOrigin.Ingest, ct);
        }
        catch (Exception e) when (e is not ParsingUnavailableException && !ct.IsCancellationRequested)
        {
            // Dropped twice, timed out, rejected or answered unreadably: the report's failure, like a parse failure.
            _logger.LogError(e, "Failed to parse {FileId}", fileId);
            return new ParseResult(null, CrashReportFileProcessStatus.Failed);
        }

        switch (CrashReportParseResults.ToEntity(_logger, response, tenant, fileId, url, date.ToInstant(), version, out var crashReport))
        {
            case CrashReportParseOutcome.Parsed:
                return new ParseResult(crashReport, null);
            case CrashReportParseOutcome.UnhandledVersion:
                _logger.LogWarning("Skipping crash report with unhandled version {Version}. FileId: {FileId}", version, fileId);
                return new ParseResult(null, CrashReportFileProcessStatus.UnhandledVersion);
            default:
                return new ParseResult(null, CrashReportFileProcessStatus.Failed);
        }
    }

    private async Task<int> WriteCrashReportsToDatabaseAsync(
        TenantId tenant,
        FilteredBatch batch,
        IReadOnlyCollection<(CrashReportFileId FileId, CrashReportEntity CrashReport)> parsedReports,
        IReadOnlyCollection<(CrashReportFileId FileId, CrashReportFileProcessStatus Status)> failures,
        CancellationToken ct)
    {
        await using var unitOfWrite = _unitOfWorkFactory.CreateUnitOfWrite();

        var now = _timeProvider.GetCurrentInstant();

        CrashReportProcessedFileEntity ProcessedFile(CrashReportFileId fileId, CrashReportFileProcessStatus status) => new()
        {
            TenantId = tenant,
            FileId = fileId,
            Status = status,
            AttemptCount = batch.PriorAttempts.GetValueOrDefault(fileId) + 1,
            ProcessedAt = now,
        };

        var processedFiles = new List<CrashReportProcessedFileEntity>();
        processedFiles.AddRange(batch.DuplicateFileIds.Select(x => ProcessedFile(x, CrashReportFileProcessStatus.Ignored)));
        processedFiles.AddRange(failures.Select(x => ProcessedFile(x.FileId, x.Status)));

        var uniqueCrashReportIds = new HashSet<CrashReportId>();
        var crashReportsList = new List<CrashReportEntity>(parsedReports.Count);
        var succeededFileIds = new List<CrashReportFileId>();
        foreach (var (fileId, crashReport) in parsedReports)
        {
            if (uniqueCrashReportIds.Add(crashReport.Id))
            {
                crashReportsList.Add(crashReport);
                succeededFileIds.Add(fileId);
            }
            else
            {
                processedFiles.Add(ProcessedFile(fileId, CrashReportFileProcessStatus.Ignored));
            }
        }

        var failedFileIds = failures.Select(x => x.FileId).ToHashSet();

        var parsedIdByFile = parsedReports.ToDictionary(x => x.FileId, x => x.CrashReport.Id);
        var linkedCrashReports = batch.NewLinks
            .Where(x => !failedFileIds.Contains(x.FileId))
            .Select(x => parsedIdByFile.TryGetValue(x.FileId, out var parsedId) && parsedId != x.CrashReportId
                ? new CrashReportToFileIdEntity { TenantId = x.TenantId, CrashReportId = parsedId, FileId = x.FileId }
                : x)
            .ToArray();

        var resolvedFileIds = succeededFileIds.Where(x => batch.PriorAttempts.ContainsKey(x)).ToArray();

        var newProcessedFiles = processedFiles.Where(x => !batch.PriorAttempts.ContainsKey(x.FileId)).ToArray();
        var updatedProcessedFiles = processedFiles.Where(x => batch.PriorAttempts.ContainsKey(x.FileId)).ToArray();

        var manifestCache = new Dictionary<ModuleManifestHash, CrashReportModuleManifestEntity>();
        foreach (var module in crashReportsList.SelectMany(x => x.Modules))
        {
            if (manifestCache.TryGetValue(module.ManifestHash, out var existing))
            {
                if (!ReferenceEquals(existing, module.Manifest))
                {
                    module.Manifest.Dispose();
                    module.Manifest = existing;
                }
            }
            else
            {
                manifestCache.Add(module.ManifestHash, module.Manifest);
            }
        }

        var crashReports = crashReportsList.ToArray();
        var moduleRows = crashReports.SelectMany(x => x.Modules).ToArray();
        var exceptionRows = crashReports.SelectMany(x => x.Exceptions).ToArray();
        var metadataRows = crashReports.Select(x => x.Metadata).OfType<CrashReportToMetadataEntity>().ToArray();
        var fileRows = crashReports.SelectMany(x => x.Files).ToArray();

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            async Task WriteAsync<TEntity>(IReadOnlyCollection<TEntity> entities) where TEntity : class, IEntity
            {
                if (entities.Count > 0) await unitOfWrite.AddOrIgnoreRangeAsync(entities, ct2);
            }

            if (resolvedFileIds.Length > 0)
                await unitOfWrite.RemoveWhereAsync<CrashReportProcessedFileEntity>(x => resolvedFileIds.Contains(x.FileId), ct2);

            await WriteAsync(crashReports);
            await WriteAsync(metadataRows);
            await WriteAsync(fileRows);
            await WriteAsync(moduleRows);
            await WriteAsync(exceptionRows);
            await WriteAsync(linkedCrashReports);
            await WriteAsync(newProcessedFiles);

            foreach (var processedFile in updatedProcessedFiles)
            {
                await unitOfWrite.AddOrUpdateAsync(processedFile, static (db, ins) => new()
                {
                    TenantId = db.TenantId,
                    FileId = db.FileId,
                    Status = ins.Status,
                    AttemptCount = ins.AttemptCount,
                    ProcessedAt = ins.ProcessedAt,
                }, ct2);
            }

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);
        return crashReports.Length;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}