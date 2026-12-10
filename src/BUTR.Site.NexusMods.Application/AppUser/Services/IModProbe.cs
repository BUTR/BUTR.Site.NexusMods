using BUTR.Site.NexusMods.Application.AppUser.Commands;
using BUTR.Site.NexusMods.Domain.Results;

namespace BUTR.Site.NexusMods.Application.AppUser.Services;

internal interface IModProbe<in TModId>
{
    Task<Result?> ProbeUpsertAndAuthorizeAsync(TModId modId, LinkModContext context, bool requireCallerOwnership, CancellationToken ct);
}