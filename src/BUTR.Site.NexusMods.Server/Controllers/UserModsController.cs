using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.Application.Mod.Commands.AddListingToMod;
using BUTR.Site.NexusMods.Application.Mod.Commands.LinkListingToUser;
using BUTR.Site.NexusMods.Application.Mod.Commands.MergeMods;
using BUTR.Site.NexusMods.Application.Mod.Commands.RemoveListingFromMod;
using BUTR.Site.NexusMods.Application.Mod.Commands.RenameMod;
using BUTR.Site.NexusMods.Application.Mod.Commands.SplitModListing;
using BUTR.Site.NexusMods.Application.Mod.Commands.UnlinkModFromUser;
using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetModMergeTargets;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetModsDistributedByOthersPaginated;
using BUTR.Site.NexusMods.Application.Mod.Queries.GetUserModsPaginated;
using BUTR.Site.NexusMods.Application.NexusModsMod.Commands.ImportAllNexusModsMods;
using BUTR.Site.NexusMods.Application.Paging;
using BUTR.Site.NexusMods.Application.SteamWorkshop.Commands.ImportAllSteamWorkshops;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.ApiResults;
using BUTR.Site.NexusMods.Server.Authentication;
using BUTR.Site.NexusMods.Server.Tenant;

using Microsoft.AspNetCore.Mvc;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.Controllers;

public sealed record RenameModRequest
{
    public required string Name { get; init; }
}

[ApiController, Route("api/v1/user/mods"), AppAuthorization, TenantRequired]
public sealed class UserModsController(ICommandDispatcher commandDispatcher, IQueryDispatcher queryDispatcher) : ApiControllerBase
{
    [HttpGet("paginated")]
    public async Task<ApiResultPaging<ModModel>> Paginated(
        [FromQuery] PagingQuery<ModModel> query, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetUserModsPaginatedQuery
        {
            Filters = query.Filters,
            Sorts = query.Sorts,
            Page = query.Page,
            PageSize = query.PageSize,
        }, ct));
    }

    [HttpGet("distributed-by-others")]
    public async Task<ApiResultPaging<DistributedByOtherModel>> DistributedByOthers(
        [FromQuery] PagingQuery<DistributedByOtherModel> query, [FromQuery] ModProviderType? provider, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetModsDistributedByOthersPaginatedQuery(provider)
        {
            Filters = query.Filters,
            Sorts = query.Sorts,
            Page = query.Page,
            PageSize = query.PageSize,
        }, ct));
    }

    [HttpPost("import/{provider}")]
    public async Task<ApiResult> Import([FromRoute] ModProviderType provider, CancellationToken ct)
    {
        var result = provider switch
        {
            ModProviderType.SteamWorkshopItem => await commandDispatcher.SendAsync(new ImportAllSteamWorkshopsCommand(), ct),
            ModProviderType.NexusModsMod => await commandDispatcher.SendAsync(new ImportAllNexusModsModsCommand(), ct),
            _ => new InvalidInputException($"Provider '{provider}' has no importer."),
        };
        return ApiOk(result);
    }

    // {**id} is a catch-all: GitHub provider ids are "owner/repo" and contain a slash.
    [HttpPost("{provider}/{**id}")]
    public async Task<ApiResult> Link([FromRoute] ModProviderType provider, [FromRoute] ModProviderModId id, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new LinkListingToUserCommand(provider, id), ct));
    }

    [HttpDelete("{modId:modId}")]
    public async Task<ApiResult> Unlink([FromRoute] ModId modId, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new UnlinkModFromUserCommand(modId), ct));
    }

    [HttpPost("{modId:modId}/rename")]
    public async Task<ApiResult> Rename([FromRoute] ModId modId, [FromBody] RenameModRequest request, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new RenameModCommand(modId, request.Name), ct));
    }

    [HttpGet("{modId:modId}/merge-targets")]
    public async Task<ApiResult<List<ModMergeTargetModel>?>> MergeTargets([FromRoute] ModId modId, CancellationToken ct)
    {
        return ApiOk(await queryDispatcher.QueryAsync(new GetModMergeTargetsQuery(modId), ct));
    }

    // {**id} is a catch-all: GitHub provider ids are "owner/repo" and contain a slash.
    [HttpPost("{modId:modId}/sources/{provider}/{**id}")]
    public async Task<ApiResult> AddSource([FromRoute] ModId modId, [FromRoute] ModProviderType provider, [FromRoute] ModProviderModId id, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new AddListingToModCommand(modId, provider, id), ct));
    }

    [HttpDelete("{modId:modId}/sources/{provider}/{**id}")]
    public async Task<ApiResult> RemoveSource([FromRoute] ModId modId, [FromRoute] ModProviderType provider, [FromRoute] ModProviderModId id, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new RemoveListingFromModCommand(modId, provider, id), ct));
    }

    [HttpPost("{modId:modId}/merge/{targetModId:modId}")]
    public async Task<ApiResult> Merge([FromRoute] ModId modId, [FromRoute] ModId targetModId, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new MergeModsCommand(modId, targetModId), ct));
    }

    [HttpPost("{modId:modId}/split/{provider}/{**id}")]
    public async Task<ApiResult> Split([FromRoute] ModId modId, [FromRoute] ModProviderType provider, [FromRoute] ModProviderModId id, CancellationToken ct)
    {
        return ApiOk(await commandDispatcher.SendAsync(new SplitModListingCommand(modId, provider, id), ct));
    }
}