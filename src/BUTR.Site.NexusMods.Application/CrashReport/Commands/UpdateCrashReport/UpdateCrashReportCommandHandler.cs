using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared;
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

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.UpdateCrashReport;

internal sealed class UpdateCrashReportCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<UpdateCrashReportCommand>
{
    public async ValueTask<Result> Handle(UpdateCrashReportCommand crashReportCommand, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var role = userService.RoleFor(tenant);

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        var reports = unitOfWrite.Query<CrashReportSearchEntity>().Where(x => x.Id == crashReportCommand.CrashReportId);
        var visible = await UserModAccess.LoadCrashReportVisibilityFilterAsync(unitOfWrite, userId, role.IsStaff(), ct);
        if (!await reports.AnyAsync(visible, ct))
            return new NotFoundException("Crash report not found!");

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            await unitOfWrite.UpsertAsync(AppUserCrashReportFeedbackEntity.Create(
                tenant,
                userId,
                crashReportCommand.CrashReportId,
                crashReportCommand.Status ?? CrashReportStatus.New,
                crashReportCommand.Comment ?? string.Empty), ct2);

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}