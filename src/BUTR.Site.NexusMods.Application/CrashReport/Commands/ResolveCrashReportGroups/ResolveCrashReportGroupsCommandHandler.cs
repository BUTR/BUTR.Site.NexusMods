using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.ResolveCrashReportGroups;

internal sealed class ResolveCrashReportGroupsCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider) : IAppCommandHandler<ResolveCrashReportGroupsCommand, ResolveCrashReportGroupsResult>
{
    public async ValueTask<Result<ResolveCrashReportGroupsResult?>> Handle(ResolveCrashReportGroupsCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var isStaff = userService.RoleFor(tenant).IsStaff();
        var comment = command.Comment ?? string.Empty;

        var wellFormed = command.Fingerprints.Where(ResolveCrashReportGroupsCommand.IsFingerprint).Distinct(StringComparer.Ordinal).ToArray();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var found = new HashSet<string>(StringComparer.Ordinal);
        if (wellFormed.Length > 0)
        {
            // The checks of ResolveCrashReportGroupCommandHandler, done once for the batch: staff need the group to
            // exist, everyone else needs a member report they can see.
            var members = unitOfWrite.Query<CrashReportSearchEntity>().Where(x => x.TenantId == tenant && wellFormed.Contains(x.Fingerprint));
            if (!isStaff)
            {
                var (visibleModuleIds, modPairStrings, ownFeedbackCrashReportIds) = await UserModAccess.LoadCrashReportVisibilityAsync(unitOfWrite, userId, ct);
                members = members.Where(UserModAccess.BuildCrashReportVisibilityFilter(visibleModuleIds, modPairStrings, ownFeedbackCrashReportIds));
            }
            found.UnionWith(await members.Select(x => x.Fingerprint).Distinct().ToListAsync(ct));
        }

        if (found.Count > 0)
        {
            var now = timeProvider.GetCurrentInstant();
            await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
            {
                foreach (var fingerprint in found)
                    await CrashReportGroupResolution.ResolveForUserAsync(
                        unitOfWrite, tenant, userId, applyVisibilityCheck: false, fingerprint, command.Status, comment, now, ct2);
                await unitOfWrite.SaveChangesAsync(ct2);
            }, ct);
        }

        return new ResolveCrashReportGroupsResult(command.Fingerprints.Select(x => Item(x, found)).ToArray());
    }

    internal static ResolveCrashReportGroupsItem Item(string fingerprint, IReadOnlySet<string> found) =>
        !ResolveCrashReportGroupsCommand.IsFingerprint(fingerprint) ? new(fingerprint, false, ResolveCrashReportGroupsCommand.NotAFingerprint)
        : found.Contains(fingerprint) ? new(fingerprint, true, null)
        : new(fingerprint, false, ResolveCrashReportGroupsCommand.NotVisible);
}
