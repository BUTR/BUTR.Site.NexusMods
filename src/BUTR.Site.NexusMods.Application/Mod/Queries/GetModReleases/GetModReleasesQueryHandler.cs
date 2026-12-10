using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetModReleases;

internal sealed class GetModReleasesQueryHandler(
    IUnitOfWorkFactory unitOfWorkFactory) : IAppQueryHandler<GetModReleasesQuery, List<ModReleaseModel>>
{
    public async ValueTask<Result<List<ModReleaseModel>?>> Handle(GetModReleasesQuery query, CancellationToken ct)
    {
        await using var unitOfRead = unitOfWorkFactory.CreateUnitOfRead();

        var moduleId = query.ModuleId;
        var result = await unitOfRead.Query<ModToReleaseEntity>()
            .Where(x => x.ModProviderType == query.ModProviderType && x.ModId == query.ModId)
            .WhereIf(moduleId != null, x => x.ModuleId == moduleId!.Value)
            .Select(x => new ModReleaseModel
            {
                ModuleId = x.ModuleId,
                ModuleVersion = x.ModuleVersion,
                UploadedAt = x.UploadedAt,
            })
            .Distinct()
            .OrderBy(x => x.UploadedAt)
            .ToListAsync(ct);
        return result;
    }
}