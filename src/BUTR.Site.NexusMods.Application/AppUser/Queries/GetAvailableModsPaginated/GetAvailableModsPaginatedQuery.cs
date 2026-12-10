using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Paging;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetAvailableModsPaginated;

public sealed record GetAvailableModsPaginatedQuery(
    ModProviderType ModProviderType) : PagingQuery<AvailableModModel>;