using BUTR.Site.NexusMods.Application.Shared.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.GOG.Commands.RemoveGOGFromUser;

internal sealed class RemoveGOGFromUserCommandHandler(
    ICurrentUserService userService,
    [FromKeyedServices(IntegrationType.GOG)] IIntegrationService integrationService)
    : RemoveIntegrationCommandHandlerBase<RemoveGOGFromUserCommand>(userService, integrationService);