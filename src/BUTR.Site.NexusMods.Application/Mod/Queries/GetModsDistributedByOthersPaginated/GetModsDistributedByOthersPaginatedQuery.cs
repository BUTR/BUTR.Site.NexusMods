using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Paging;
using BUTR.Site.NexusMods.Domain.Enums;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetModsDistributedByOthersPaginated;

public sealed record GetModsDistributedByOthersPaginatedQuery(
    ModProviderType? Provider) : PagingQuery<DistributedByOtherModel>;