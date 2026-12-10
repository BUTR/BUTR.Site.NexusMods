using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;

using NodaTime;
using NodaTime.Extensions;

using System;

namespace BUTR.Site.NexusMods.Application.CrashReport.Commands.SaveCrashReportView;

internal sealed class SaveCrashReportViewCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider) : IAppCommandHandler<SaveCrashReportViewCommand>
{
    internal const int MaxViewsPerUser = 50;

    public async ValueTask<Result> Handle(SaveCrashReportViewCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;
        var now = timeProvider.GetCurrentInstant();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();

        CrashReportSavedViewEntity? existing = null;
        if (command.ViewId is { } viewId)
        {
            existing = await unitOfWrite.Query<CrashReportSavedViewEntity>()
                .FirstOrThrowAsync(x => x.UserId == userId && x.ViewId == viewId, "Saved view not found.", ct);
        }
        else if (await unitOfWrite.Query<CrashReportSavedViewEntity>().CountAsync(x => x.TenantId == tenant && x.UserId == userId, ct) >= MaxViewsPerUser)
        {
            return new InvalidInputException($"You can have at most {MaxViewsPerUser} saved views. Delete one before saving another.");
        }

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            if (existing is not null)
            {
                existing.Update(command.Name, command.Payload, now);
            }
            else
            {
                var view = CrashReportSavedViewEntity.Create(tenant, userId, command.Name, command.Payload, now);
                unitOfWrite.Add(view);
            }

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}