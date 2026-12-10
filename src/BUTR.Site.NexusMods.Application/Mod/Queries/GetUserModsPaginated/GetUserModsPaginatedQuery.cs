using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Paging;

namespace BUTR.Site.NexusMods.Application.Mod.Queries.GetUserModsPaginated;

public sealed record GetUserModsPaginatedQuery : PagingQuery<ModModel>;