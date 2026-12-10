using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.LogoutEverywhere;

internal sealed class LogoutEverywhereCommandHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppCommandHandler<LogoutEverywhereCommand>
{
    public async ValueTask<Result> Handle(LogoutEverywhereCommand command, CancellationToken ct)
    {
        var userId = userService.UserId;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);

        var user = await unitOfWrite.Query<AppUserEntity>()
            .IgnoreQueryFilters()
            .FirstOrThrowAsync(x => x.Id == userId, "User not found", ct);

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            user.RevokeAllTokens();
            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}