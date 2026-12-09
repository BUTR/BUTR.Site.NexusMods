using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Authentication.Services;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Application.Steam.HttpClients;
using BUTR.Site.NexusMods.Application.Steam.Services;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.Steam.Commands.AuthenticateViaOAuth2;

internal sealed class AuthenticateViaOAuth2CommandHandler(
    [FromKeyedServices(IntegrationType.Steam)] IIntegrationService integrationService,
    ISteamOwnershipService steamOwnershipService,
    ISteamAPIClient steamAPIClient,
    ISteamRegistrationTicketStore registrationTicketStore,
    IUserInfoProvider userInfoProvider) : IAppCommandHandler<AuthenticateViaOAuth2Command, TokenResponse>
{
    public async ValueTask<Result<TokenResponse?>> Handle(AuthenticateViaOAuth2Command command, CancellationToken ct)
    {
        var (error, steamUserIdOrNull) = await steamOwnershipService.ConfirmIdentityAsync(command.Queries, ct);
        if (error is not null)
            return error;
        var steamUserId = steamUserIdOrNull!.Value;

        var userInfo = await steamAPIClient.GetUserInfoAsync(steamUserId, ct)
            .OrThrowFailureAsync("Failed to get user info!");

        // Steam has now spent the assertion's nonce, so registration redeems this ticket instead of re-checking it.
        var integration = await integrationService.GetIntegration(userInfo.Id, ct);
        if (integration is null)
            return new RegistrationRequiredException("No account found for this identity. Please register.", registrationTicketStore.Issue(steamUserId, command.Queries));

        var userId = integration.UserId;

        if (integrationService.DecryptConfiguration(integration, SerializerContext.Default.SteamConfiguration) is null)
            await integrationService.UpdateConfigurationAsync(userId, SteamConfiguration.Create(userInfo.Id, userInfo.Username, command.Queries), SerializerContext.Default.SteamConfiguration, ct);

        // Provider name; the editable username (if any) is overlaid from metadata when the profile is read.
        return await userInfoProvider.IssueTokenResponseAsync(userId, userInfo.Username, userInfo.AvatarUrl, AuthenticationProviderType.Steam, ct);
    }
}