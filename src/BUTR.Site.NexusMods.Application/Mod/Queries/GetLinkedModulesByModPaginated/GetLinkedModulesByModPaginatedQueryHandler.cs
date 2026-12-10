using BUTR.Site.NexusMods.Application.Mod.Queries.GetModsToModulesPaginated;
using BUTR.Site.NexusMods.Domain.Repository;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetLinkedModulesByModPaginated;

internal sealed class GetLinkedModulesByModPaginatedQueryHandler(
    IUnitOfWorkFactory unitOfWorkFactory)
    : BaseGetModsToModulesPaginatedQueryHandler<GetLinkedModulesByModPaginatedQuery>(unitOfWorkFactory);