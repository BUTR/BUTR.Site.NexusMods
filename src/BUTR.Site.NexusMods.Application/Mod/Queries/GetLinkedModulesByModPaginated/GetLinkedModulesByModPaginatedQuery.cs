using BUTR.Site.NexusMods.Application.Mod.Queries.GetModsToModulesPaginated;
using BUTR.Site.NexusMods.Domain.Enums;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetLinkedModulesByModPaginated;

public sealed record GetLinkedModulesByModPaginatedQuery(
    ModProviderType ModProviderType, ModToModuleLinkType LinkType) : BaseGetModsToModulesPaginatedQuery(ModProviderType, LinkType);