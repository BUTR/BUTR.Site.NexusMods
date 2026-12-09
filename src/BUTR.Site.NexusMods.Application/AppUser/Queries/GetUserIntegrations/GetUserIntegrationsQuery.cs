using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Queries;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetUserIntegrations;

public sealed record GetUserIntegrationsQuery : IAppQuery<List<UserIntegrationModel>>;