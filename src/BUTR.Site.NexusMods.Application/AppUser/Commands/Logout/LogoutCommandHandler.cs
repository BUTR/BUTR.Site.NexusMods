using BUTR.Site.NexusMods.Application.Authentication;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

using NodaTime;
using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.Logout;

internal sealed class LogoutCommandHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider) : IAppCommandHandler<LogoutCommand>
{
    public async ValueTask<Result> Handle(LogoutCommand command, CancellationToken ct)
    {
        var userId = userService.UserId;
        var now = timeProvider.GetCurrentInstant();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            // No token outlives issue time + Lifetime, and this one was issued before now.
            var revoked = AppUserRevokedTokenEntity.Revoke(userId, userService.TokenUid, now + Duration.FromTimeSpan(AppTokenDefaults.Lifetime));
            await unitOfWrite.AddOrIgnoreAsync(revoked, ct2);

            await unitOfWrite.Query<AppUserRevokedTokenEntity>()
                .Where(x => x.UserId == userId && x.ExpiresAt <= now)
                .ExecuteDeleteAsync(ct2);

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}
