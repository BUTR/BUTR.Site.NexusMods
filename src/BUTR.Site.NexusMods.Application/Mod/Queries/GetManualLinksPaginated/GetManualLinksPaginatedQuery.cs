using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Paging;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetManualLinksPaginated;

public sealed record GetManualLinksPaginatedQuery
    : PagingQuery<ManualLinkModel>;