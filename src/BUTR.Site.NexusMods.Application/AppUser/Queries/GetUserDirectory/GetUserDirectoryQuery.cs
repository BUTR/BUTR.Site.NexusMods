using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Enums;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetUserDirectory;

public sealed record GetUserDirectoryQuery(
    string Search, IntegrationType Scope = IntegrationType.None) : IAppQuery<List<DirectoryUserModel>>;