using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetRoleGrants;

public sealed record GetRoleGrantsQuery : IAppQuery<List<RoleGrantModel>>;