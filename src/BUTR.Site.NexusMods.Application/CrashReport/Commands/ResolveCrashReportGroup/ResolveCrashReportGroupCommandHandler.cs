using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.CrashReport.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.ResolveCrashReportGroup;

internal sealed class ResolveCrashReportGroupCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider) : IAppCommandHandler<ResolveCrashReportGroupCommand>
{
    public async ValueTask<Result> Handle(ResolveCrashReportGroupCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var role = userService.RoleFor(tenant);

        if (string.IsNullOrEmpty(command.Fingerprint))
            return Result.Success();

        var status = command.Status ?? CrashReportFingerprintStatus.Unresolved;
        var comment = command.Comment ?? string.Empty;

        var isStaff = role.IsStaff();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        // Staff skip the visibility check, not the existence one: a resolution row needs a group to belong to.
        if (isStaff && !await unitOfWrite.Query<CrashReportSearchEntity>().AnyAsync(x => x.TenantId == tenant && x.Fingerprint == command.Fingerprint, ct))
            return new NotFoundException("Crash report group not found!");

        if (!await CrashReportGroupResolution.ResolveForUserAsync(
                unitOfWrite, tenant, userId, applyVisibilityCheck: !isStaff,
                command.Fingerprint, status, comment, timeProvider.GetCurrentInstant(), ct))
            return new NotFoundException("Crash report group not found!");
        await unitOfWrite.SaveChangesAsync(ct);

        return Result.Success();
    }
}