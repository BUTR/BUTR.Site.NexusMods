using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Parsing.CrashReports;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.CleanLegacyCrashReportExceptions;

internal sealed class CleanLegacyCrashReportExceptionsCommandHandler(
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<CleanLegacyCrashReportExceptionsCommand, int>
{
    private const int BatchSize = 500;

    public async ValueTask<Result<int>> Handle(CleanLegacyCrashReportExceptionsCommand command, CancellationToken ct)
    {
        var cleaned = 0;
        Guid? after = null;
        while (true)
        {
            ct.ThrowIfCancellationRequested();

            await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();
            var reports = await LegacyBatch(unitOfWrite.Query<CrashReportEntity>(), after, BatchSize).ToListAsync(ct);
            if (reports.Count == 0) break;

            var ids = reports.Select(x => x.Id).ToArray();
            var searchRows = await unitOfWrite.Query<CrashReportSearchEntity>().Where(x => ids.Contains(x.Id)).ToListAsync(ct);

            foreach (var report in reports)
            {
                var text = LegacyHtmlExceptionText.Clean(report.Exception);
                if (text == report.Exception) continue;
                report.Exception = text;
                cleaned++;
            }
            foreach (var row in searchRows)
                row.Exception = LegacyHtmlExceptionText.Clean(row.Exception);

            await unitOfWrite.SaveChangesAsync(ct);

            after = (Guid) reports[^1].Id;
            if (reports.Count < BatchSize) break;
        }

        return cleaned;
    }

    /// <summary>The next legacy HTML reports (version 12 and older) after <paramref name="after"/>, in id order.</summary>
    internal static IQueryable<CrashReportEntity> LegacyBatch(IQueryable<CrashReportEntity> reports, Guid? after, int size) => reports
        .Where(x => (byte) x.Version <= 12)
        .Where(x => after == null || (Guid) x.Id > after)
        .OrderBy(x => x.Id)
        .Take(size);
}
