using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetRoleGrants;

internal sealed class GetRoleGrantsQueryHandler(
    ITenantContextAccessor tenantContextAccessor,
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetRoleGrantsQuery, List<RoleGrantModel>?>
{
    public async ValueTask<Result<List<RoleGrantModel>?>> Handle(GetRoleGrantsQuery query, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;

        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var grants = await (from g in unitOfRead.Query<AppUserRoleGrantEntity>().Where(x => x.TenantId == tenant)
                            join i in unitOfRead.Query<IntegrationEntity>() on new { g.IntegrationType, g.IntegrationUserId } equals new { i.IntegrationType, i.IntegrationUserId }
                            select new { i.UserId, g.Role, g.IntegrationType, g.GrantedBy, g.GrantedAt })
            .ToListAsync(ct);

        var nameIds = grants.Select(x => x.UserId)
            .Concat(grants.Where(x => x.GrantedBy is not null).Select(x => x.GrantedBy!.Value))
            .Distinct()
            .ToList();
        var entries = await UserIdentityDirectory.LoadAsync(unitOfRead, nameIds, ct);

        return grants
            .OrderByDescending(x => x.GrantedAt)
            .Select(x => new RoleGrantModel
            {
                UserId = (Guid) x.UserId,
                UserName = entries[x.UserId].DisplayName,
                Role = x.Role,
                GrantedVia = x.IntegrationType,
                GrantedBy = x.GrantedBy is { } by ? (Guid) by : null,
                GrantedByName = x.GrantedBy is { } by2 ? entries.GetValueOrDefault(by2)?.DisplayName : null,
                GrantedAt = x.GrantedAt,
            })
            .ToList();
    }
}