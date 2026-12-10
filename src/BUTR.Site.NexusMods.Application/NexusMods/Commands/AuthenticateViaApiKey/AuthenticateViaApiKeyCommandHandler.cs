using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Authentication.Services;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.NexusMods.Commands.AuthenticateViaApiKey;

internal sealed class AuthenticateViaApiKeyCommandHandler(
    [FromKeyedServices(IntegrationType.NexusMods)] IIntegrationService integrationService,
    INexusModsApiClient nexusModsApiClient,
    IUserInfoProvider userInfoProvider) : IAppCommandHandler<AuthenticateViaApiKeyCommand, TokenResponse>
{
    public async ValueTask<Result<TokenResponse?>> Handle(AuthenticateViaApiKeyCommand command, CancellationToken ct)
    {
        var validation = await nexusModsApiClient.ValidateAPIKeyAsync(command.ApiKey, ct);
        if (validation.IsInvalid)
            return new FailureException("The Nexus Mods API key was rejected. Please check the key and try again.");
        if (validation.Value is not { } userInfo)
            return new FailureException("Failed to reach Nexus Mods. Please try again later.");

        var integration = await integrationService.GetIntegrationOrThrowAsync(userInfo.UserId, ct);

        var userId = integration.UserId;

        if (integrationService.DecryptConfiguration(integration, SerializerContext.Default.NexusModsConfiguration) is null)
            await integrationService.UpdateConfigurationAsync(userId, NexusModsConfiguration.FromApiKey(userInfo), SerializerContext.Default.NexusModsConfiguration, ct);

        // Provider name; the editable username (if any) is overlaid from metadata when the profile is read.
        return await userInfoProvider.IssueTokenResponseAsync(userId, userInfo.Name.Value, userInfo.ProfileUrl, AuthenticationProviderType.NexusMods, ct);
    }
}