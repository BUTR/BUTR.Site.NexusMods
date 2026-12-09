using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetUserIntegrations;

internal sealed class GetUserIntegrationsQueryHandler(
    ICurrentUserService userService,
    IIntegrationServiceResolver integrationServiceResolver,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetUserIntegrationsQuery, List<UserIntegrationModel>?>
{
    public async ValueTask<Result<List<UserIntegrationModel>?>> Handle(GetUserIntegrationsQuery query, CancellationToken ct)
    {
        var userId = userService.UserId;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var rows = await unitOfRead.Query<IntegrationEntity>()
            .Where(x => x.UserId == userId)
            .ToListAsync(ct);

        return rows
            .Select(x =>
            {
                var display = integrationServiceResolver.Get(x.IntegrationType).GetDisplayInfo(x);
                return new UserIntegrationModel
                {
                    Type = x.IntegrationType,
                    ExternalId = x.IntegrationUserId.Value,
                    Name = display?.Name,
                    ProfileUrl = display?.ProfileUrl,
                    InvalidatedAt = x.InvalidatedAt,
                };
            })
            .ToList();
    }
}