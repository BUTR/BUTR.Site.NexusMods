using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.DeleteCrashReportView;

internal sealed class DeleteCrashReportViewCommandHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<DeleteCrashReportViewCommand>
{
    public async ValueTask<Result> Handle(DeleteCrashReportViewCommand command, CancellationToken ct)
    {
        var userId = userService.UserId;
        var viewId = command.ViewId;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            await unitOfWrite.RemoveWhereAsync<CrashReportSavedViewEntity>(x =>
                x.UserId == userId && x.ViewId == viewId, ct2);

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}