using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Paging;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Querying.Paging;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetLinkedModulesPaginated;

public sealed record GetLinkedModulesPaginatedQuery(
    AppUserToModuleLinkType LinkType) : PagingQuery<ManuallyLinkedUserModulesModel>;