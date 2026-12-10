using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Queries;
using BUTR.Site.NexusMods.Domain.Enums;

namespace BUTR.Site.NexusMods.Application.AppUser.Queries.GetIntegrationDetachPreview;

public sealed record GetIntegrationDetachPreviewQuery(IntegrationType IntegrationType) : IAppQuery<List<IntegrationDetachPreviewModel>>;