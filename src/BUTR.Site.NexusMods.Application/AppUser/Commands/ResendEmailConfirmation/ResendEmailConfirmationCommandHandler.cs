using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.ResendEmailConfirmation;

internal sealed class ResendEmailConfirmationCommandHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider) : IAppCommandHandler<ResendEmailConfirmationCommand>
{
    public async ValueTask<Result> Handle(ResendEmailConfirmationCommand command, CancellationToken ct)
    {
        var userId = userService.UserId;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);

        var user = await unitOfWrite.Query<AppUserEntity>()
            .IgnoreQueryFilters()
            .FirstOrThrowAsync(x => x.Id == userId, "User not found", ct);

        var now = timeProvider.GetCurrentInstant();

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            user.RefreshEmailConfirmation(now);
            await EmailConfirmationThrottle.EnsureCanSendAsync(unitOfWrite, userId, now, ct2);

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}