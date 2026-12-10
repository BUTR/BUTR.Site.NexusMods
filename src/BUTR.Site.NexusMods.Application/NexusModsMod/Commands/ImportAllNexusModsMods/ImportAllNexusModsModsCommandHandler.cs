using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Mod;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.NexusMods.Services;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;
using BUTR.Site.NexusMods.Domain.Results;
using BUTR.Site.NexusMods.Domain.Services;
using BUTR.Site.NexusMods.Shared.Helpers;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using NodaTime.Extensions;

using System.Globalization;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Commands.ImportAllNexusModsMods;

internal sealed class ImportAllNexusModsModsCommandHandler(
    ITenantContextAccessor tenantContextAccessor,
    ICurrentUserService userService,
    IUnitOfWorkFactory unitOfWorkFactory,
    [FromKeyedServices(IntegrationType.NexusMods)] IIntegrationService integrationService,
    INexusModsApiKeyRevalidator apiKeyRevalidator,
    INexusModsApiV2Client nexusModsApiV2Client,
    TimeProvider timeProvider) : IAppCommandHandler<ImportAllNexusModsModsCommand>
{
    private const int PageSize = 50;

    public async ValueTask<Result> Handle(ImportAllNexusModsModsCommand command, CancellationToken ct)
    {
        var tenant = tenantContextAccessor.Current;
        var userId = userService.UserId;

        if (userService.NexusModsUserId is not { } nexusUserId)
            return new AccessDeniedException("User does not have a linked Nexus Mods account!");

        var (integration, configuration) = await integrationService.GetData(nexusUserId, SerializerContext.Default.NexusModsConfiguration, ct);
        if (integration is null || configuration?.APIKey is not { } apiKey || apiKey == NexusModsApiKey.None)
            return new AccessDeniedException("User does not have a valid Nexus Mods API key!");

        var gameId = TenantUtils.FromTenantToNexusModsId(tenant);

        var offset = 0;
        while (true)
        {
            var page = await nexusModsApiV2Client.GetUserModsAsync(nexusUserId, gameId, offset, PageSize, apiKey, ct);
            if (page is null)
            {
                await apiKeyRevalidator.CheckAfterFailureAsync(integration.UserId, apiKey, ct);
                return new NotFoundException("Failed to fetch mods from Nexus Mods.");
            }

            await using var unitOfWrite = unitOfWorkFactory.CreateUnitOfWrite();
            await unitOfWrite.ExecuteInTransactionAsync(async ct2 =>
            {
                foreach (var mod in page.Mods)
                {
                    var providerModId = ModProviderModId.From(mod.ModId.Value.ToString(CultureInfo.InvariantCulture));

                    await ModListings.UpsertAndLinkAsync(unitOfWrite, tenant, IntegrationType.NexusMods, integration.IntegrationUserId, ModProviderType.NexusModsMod, providerModId, ModNames.FromProvider(mod.Name), userId, timeProvider.GetCurrentInstant(), ct2);
                }

                await unitOfWrite.SaveChangesAsync(ct2);
            }, ct);

            offset += PageSize;
            if (offset >= page.TotalCount || page.Mods.Count == 0)
                break;
        }

        return Result.Success();
    }
}