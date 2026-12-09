using BUTR.Site.NexusMods.Application.Shared.Commands;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.GitHub.Commands.RemoveGitHubFromUser;

internal sealed class RemoveGitHubFromUserCommandHandler(
    ICurrentUserService userService,
    [FromKeyedServices(IntegrationType.GitHub)] IIntegrationService integrationService)
    : RemoveIntegrationCommandHandlerBase<RemoveGitHubFromUserCommand>(userService, integrationService);