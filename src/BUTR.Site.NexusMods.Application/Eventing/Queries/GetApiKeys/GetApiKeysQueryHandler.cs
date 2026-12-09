using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

using System.Collections.Generic;

namespace BUTR.Site.NexusMods.Application.Eventing.Queries.GetApiKeys;

internal sealed class GetApiKeysQueryHandler(
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetApiKeysQuery, List<ApiKeyModel>>
{
    public async ValueTask<Result<List<ApiKeyModel>?>> Handle(GetApiKeysQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead(TenantId.None);

        var keys = await unitOfRead.Query<ApiKeyEntity>()
            .Where(x => x.UserId == userId)
            .OrderBy(x => x.CreatedAt)
            .Select(x => new ApiKeyModel
            {
                Id = x.Id,
                Name = x.Name,
                KeyPrefix = x.KeyPrefix,
                CreatedAt = x.CreatedAt,
                LastUsedAt = x.LastUsedAt,
                RevokedAt = x.RevokedAt,
            })
            .ToListAsync(ct);

        return keys;
    }
}