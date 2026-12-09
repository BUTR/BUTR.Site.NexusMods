using BUTR.Site.NexusMods.Application.AppUser.Commands.DetachIntegration;
using BUTR.Site.NexusMods.Application.AppUser.Commands.MergeAccount;
using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.AppUser.Queries.GetIntegrationDetachPreview;
using BUTR.Site.NexusMods.Application.AppUser.Queries.GetIntegrationRemovePreview;
using BUTR.Site.NexusMods.Application.AppUser.Queries.GetUserIntegrations;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/user/integrations"), AppAuthorization, TenantNone]
public sealed class UserIntegrationsController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpGet("")]
    public async Task<ApiResult<List<UserIntegrationModel>?>> List(CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetUserIntegrationsQuery(), ct));
    }

    [HttpGet("{integrationType}/detach-preview")]
    public async Task<ApiResult<List<IntegrationDetachPreviewModel>?>> DetachPreview(
        [FromRoute] IntegrationType integrationType, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetIntegrationDetachPreviewQuery(integrationType), ct));
    }

    [HttpGet("{integrationType}/remove-preview")]
    public async Task<ApiResult<IntegrationRemovePreviewModel?>> RemovePreview(
        [FromRoute] IntegrationType integrationType, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetIntegrationRemovePreviewQuery(integrationType), ct));
    }

    [HttpPost("{integrationType}/detach"), AppBearerOnlyAuthorization]
    public async Task<ApiResult> Detach(
        [FromRoute] IntegrationType integrationType, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new DetachIntegrationCommand(integrationType), ct));
    }

    /// <summary>
    /// Completes a merge the caller was offered a ticket for by a link attempt that hit an identity
    /// owned by another account.
    /// </summary>
    [HttpPost("merge"), AppBearerOnlyAuthorization]
    public async Task<ApiResult> Merge(
        [FromBody] MergeAccountCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }
}