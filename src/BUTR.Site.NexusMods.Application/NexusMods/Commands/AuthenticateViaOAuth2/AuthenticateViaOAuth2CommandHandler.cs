using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Authentication.Services;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.NexusMods.Commands.AuthenticateViaOAuth2;

internal sealed class AuthenticateViaOAuth2CommandHandler(
    [FromKeyedServices(IntegrationType.NexusMods)] IIntegrationService integrationService,
    INexusModsUserClient nexusModsUserClient,
    IUserInfoProvider userInfoProvider,
    IMemoryCache memoryCache) : IAppCommandHandler<AuthenticateViaOAuth2Command, TokenResponse>
{
    public async ValueTask<Result<TokenResponse?>> Handle(AuthenticateViaOAuth2Command command, CancellationToken ct)
    {
        if (NexusModsOAuthState.Take(memoryCache, command.State) is not { } codeVerifier)
            return new FailureException("This sign-in has expired or was not started here. Please try again.");

        var tokens = await nexusModsUserClient.CreateTokensAsync(command.Code, codeVerifier, ct)
            .OrThrowFailureAsync("Failed to authorize!");

        var userInfo = await nexusModsUserClient.GetUserInfoAsync(tokens.AccessToken, null, ct)
            .OrThrowFailureAsync("Failed to get user info!");

        var (integration, storedConfiguration) = await integrationService.GetData(userInfo.UserId, SerializerContext.Default.NexusModsConfiguration, ct);
        if (integration is null)
            return new NotFoundException("No account found for this identity. Please register.");

        var userId = integration.UserId;

        // An unreadable stored configuration is replaced by the one this sign-in just proved.
        var configuration = storedConfiguration?.WithRefreshedTokens(tokens.AccessToken, tokens.RefreshToken)
                            ?? NexusModsConfiguration.FromOAuth(userInfo, tokens.AccessToken, tokens.RefreshToken);

        await integrationService.UpdateConfigurationAsync(userId, configuration, SerializerContext.Default.NexusModsConfiguration, ct);

        return await userInfoProvider.IssueTokenResponseAsync(userId, configuration.Name.Value, configuration.ProfileUrl, AuthenticationProviderType.NexusMods, ct);
    }
}