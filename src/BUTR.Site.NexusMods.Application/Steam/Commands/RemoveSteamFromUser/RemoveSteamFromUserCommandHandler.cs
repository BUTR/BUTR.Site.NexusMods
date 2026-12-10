using BUTR.Site.NexusMods.Application.Shared.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.Steam.Commands.RemoveSteamFromUser;

internal sealed class RemoveSteamFromUserCommandHandler(
    ICurrentUserService userService,
    [FromKeyedServices(IntegrationType.Steam)] IIntegrationService integrationService)
    : RemoveIntegrationCommandHandlerBase<RemoveSteamFromUserCommand>(userService, integrationService);