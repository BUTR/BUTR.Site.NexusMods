using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Paging;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetOverviewLinkedModsPaginated;

public sealed record GetOverviewLinkedModsPaginatedQuery(
    ModProviderType ModProviderType) : PagingQuery<OverviewLinkedModsModel>;