using BUTR.Site.NexusMods.Server.Persistence.Repository;

using Microsoft.Extensions.Diagnostics.HealthChecks;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Utils;

internal sealed class DatabaseHealthCheck(BaseAppDbContext dbContext) : IHealthCheck
{
    public const string ReadyTag = "ready";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default) =>
        await dbContext.Database.CanConnectAsync(ct)
            ? HealthCheckResult.Healthy()
            : new HealthCheckResult(context.Registration.FailureStatus, "The database is unreachable.");
}
