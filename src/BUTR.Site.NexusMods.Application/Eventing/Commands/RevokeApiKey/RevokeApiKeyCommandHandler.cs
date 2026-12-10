using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Eventing.Services;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

using NodaTime.Extensions;

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.RevokeApiKey;

internal sealed class RevokeApiKeyCommandHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    IApiKeyAuthenticator apiKeyAuthenticator,
    TimeProvider timeProvider) : IAppCommandHandler<RevokeApiKeyCommand>
{
    public async ValueTask<Result> Handle(RevokeApiKeyCommand command, CancellationToken ct)
    {
        var userId = userService.UserId;
        var now = timeProvider.GetCurrentInstant();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);

        var key = await unitOfWrite.Query<ApiKeyEntity>().FirstOrDefaultAsync(x => x.Id == command.ApiKeyId && x.UserId == userId, ct);
        if (key is null)
            return new NotFoundException("API key not found.");
        if (key.RevokedAt is not null)
            return Result.Success();

        key.Revoke(now);
        await unitOfWrite.SaveChangesAsync(ct);

        apiKeyAuthenticator.Invalidate(key.KeyPrefix);

        return Result.Success();
    }
}