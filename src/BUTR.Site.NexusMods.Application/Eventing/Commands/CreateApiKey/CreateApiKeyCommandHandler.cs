using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Eventing.Models;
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

namespace BUTR.Site.NexusMods.Application.Eventing.Commands.CreateApiKey;

internal sealed class CreateApiKeyCommandHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    TimeProvider timeProvider) : IAppCommandHandler<CreateApiKeyCommand, CreatedApiKeyModel>
{
    internal const int MaxActiveKeys = 25;

    public async ValueTask<Result<CreatedApiKeyModel?>> Handle(CreateApiKeyCommand command, CancellationToken ct)
    {
        var userId = userService.UserId;
        var now = timeProvider.GetCurrentInstant();

        await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite(TenantId.None);

        if (await unitOfWrite.Query<ApiKeyEntity>().CountAsync(x => x.UserId == userId && x.RevokedAt == null, ct) >= MaxActiveKeys)
            return new InvalidInputException($"You can have at most {MaxActiveKeys} active API keys. Revoke one before creating another.");

        var generated = ApiKeyToken.Generate();
        var entity = ApiKeyEntity.Create(userId, command.Name.Trim(), generated.Prefix, generated.Hash, now);

        unitOfWrite.Add(entity);
        await unitOfWrite.SaveChangesAsync(ct);

        return new CreatedApiKeyModel
        {
            Id = entity.Id,
            Name = entity.Name,
            Key = generated.RawKey,
            CreatedAt = entity.CreatedAt,
        };
    }
}