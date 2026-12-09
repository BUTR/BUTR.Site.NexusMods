using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.ConfirmEmail;

internal sealed class ConfirmEmailCommandHandler(
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider) : IAppCommandHandler<ConfirmEmailCommand>
{
    public async ValueTask<Result> Handle(ConfirmEmailCommand command, CancellationToken ct)
    {
        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);

        var user = await unitOfWrite.Query<AppUserEntity>()
            .IgnoreQueryFilters()
            .FirstOrThrowAsync(x => x.EmailConfirmationToken == command.Token, "Invalid or expired confirmation link.", ct);

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            user.ConfirmEmail(command.Token, timeProvider.GetCurrentInstant());
            user.BumpMetadataVersion();

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return Result.Success();
    }
}