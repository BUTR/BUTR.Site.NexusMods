using BUTR.Site.NexusMods.Application.CrashReport.HttpClients;
using BUTR.Site.NexusMods.Application.CrashReport.Services;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using System.Text;

namespace BUTR.Site.NexusMods.Application.CrashReport.Queries.GetCrashReport;

internal sealed class GetCrashReportQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICrashReporterClient crashReporterClient) : IAppQueryHandler<GetCrashReportQuery, string?>
{
    public async ValueTask<Result<string?>> Handle(GetCrashReportQuery query, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        if (await crashReporterClient.GetCrashReportAsync(tenant, query.Id, ct) is not { } report)
            return new NotFoundException("Crash report not found.");
        return Encoding.UTF8.GetString(report);
    }
}