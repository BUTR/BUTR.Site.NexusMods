using BUTR.Site.NexusMods.Application.Discord.Commands.SetDiscordGlobalMetadata;
using BUTR.Site.NexusMods.Application.Dispatch;
using BUTR.Site.NexusMods.DependencyInjection;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Server.Extensions;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Server.BackgroundServices;

[HostedService]
internal sealed class DiscordLinkedRolesService : BackgroundService
{
    private readonly ILogger _logger;
    private readonly IServiceScopeFactory _scopeFactory;

    public DiscordLinkedRolesService(ILogger<DiscordLinkedRolesService> logger, IServiceScopeFactory scopeFactory)
    {
        _logger = logger;
        _scopeFactory = scopeFactory;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var scope = _scopeFactory.CreateAsyncScope().WithTenant(TenantId.None);
        var commandDispatcher = scope.ServiceProvider.GetRequiredService<ICommandDispatcher>();

        var result = await commandDispatcher.SendAsync(new SetDiscordGlobalMetadataCommand(), stoppingToken);
        if (result.IsFailure)
            _logger.LogError("Failed to update Discord's global role-connection metadata!");
    }
}