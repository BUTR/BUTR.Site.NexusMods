using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Paging;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetModsToModulesPaginated;

public record BaseGetModsToModulesPaginatedQuery(
    ModProviderType ModProviderType, ModToModuleLinkType LinkType) : PagingQuery<LinkedModulesByModModel>;