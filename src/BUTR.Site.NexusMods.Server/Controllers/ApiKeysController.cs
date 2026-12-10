using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Eventing.Commands.CreateApiKey;
using BUTR.Site.NexusMods.Application.Eventing.Commands.RevokeApiKey;
using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.Eventing.Queries.GetApiKeys;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

[ApiController, Route("api/v1/user/api-keys"), AppBearerOnlyAuthorization, TenantNone]
public sealed class ApiKeysController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpGet]
    public async Task<ApiResult<List<ApiKeyModel>?>> List(CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetApiKeysQuery(), ct));
    }

    [HttpPost]
    public async Task<ApiResult<CreatedApiKeyModel?>> Create(
        [FromBody] CreateApiKeyCommand command, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(command, ct));
    }

    [HttpDelete("{apiKeyId:apiKeyId}")]
    public async Task<ApiResult> Revoke([FromRoute] ApiKeyId apiKeyId, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new RevokeApiKeyCommand(apiKeyId), ct));
    }
}