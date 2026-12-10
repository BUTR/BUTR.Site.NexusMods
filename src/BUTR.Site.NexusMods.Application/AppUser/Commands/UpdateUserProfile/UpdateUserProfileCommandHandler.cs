using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Querying;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.AppUser.Commands.UpdateUserProfile;

internal sealed class UpdateUserProfileCommandHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    IUserInfoProvider userInfoProvider,
    TimeProvider timeProvider) : IAppCommandHandler<UpdateUserProfileCommand, AppUserProfileData>
{
    public async ValueTask<Result<AppUserProfileData?>> Handle(UpdateUserProfileCommand command, CancellationToken ct)
    {
        var userId = userService.UserId;

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);

        var user = await unitOfWrite.Query<AppUserEntity>()
            .IgnoreQueryFilters()
            .FirstOrThrowAsync(x => x.Id == userId, "User not found", ct);

        var now = timeProvider.GetCurrentInstant();
        var emailChanged = !string.IsNullOrWhiteSpace(command.Email) && !string.Equals(command.Email.Trim(), user.Email, StringComparison.OrdinalIgnoreCase);
        if (emailChanged)
            await EmailConfirmationThrottle.EnsureCanSendAsync(unitOfWrite, userId, now, ct);

        await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
        {
            var changed = false;

            if (!string.IsNullOrWhiteSpace(command.Username) && !string.Equals(command.Username.Trim(), user.Username, StringComparison.Ordinal))
            {
                user.ChangeUsername(command.Username);
                changed = true;
            }

            if (emailChanged)
            {
                user.ChangeEmail(command.Email!, now);
                changed = true;
            }

            if (changed)
                user.BumpMetadataVersion();

            await unitOfWrite.SaveChangesAsync(ct2);
        }, ct);

        return await userInfoProvider.GetProfileData(userId, ct);
    }
}