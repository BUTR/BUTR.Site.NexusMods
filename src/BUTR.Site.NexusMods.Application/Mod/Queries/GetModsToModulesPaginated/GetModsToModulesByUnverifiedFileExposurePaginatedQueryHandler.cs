using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Repository;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetModsToModulesPaginated;

internal class GetModsToModulesByUnverifiedFileExposurePaginatedQueryHandler(IUnitOfWorkFactory unitOfWorkFactory)
    : BaseGetModsToModulesPaginatedQueryHandler<GetModsToModulesByUnverifiedFileExposurePaginatedQuery>(unitOfWorkFactory);