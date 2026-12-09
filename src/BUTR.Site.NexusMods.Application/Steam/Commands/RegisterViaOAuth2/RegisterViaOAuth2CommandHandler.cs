using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Application.Steam.HttpClients;
using BUTR.Site.NexusMods.Application.Steam.Services;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.Steam.Commands.RegisterViaOAuth2;

internal sealed class RegisterViaOAuth2CommandHandler(
    [FromKeyedServices(IntegrationType.Steam)] IIntegrationService integrationService,
    ISteamOwnershipService steamOwnershipService,
    ISteamAPIClient steamAPIClient,
    ISteamRegistrationTicketStore registrationTicketStore,
    IUserInfoProvider userInfoProvider) : IAppCommandHandler<RegisterViaOAuth2Command, TokenResponse>
{
    internal const string AlreadyRegisteredMessage = "An account with this Steam account already exists. Please sign in instead.";

    public async ValueTask<Result<TokenResponse?>> Handle(RegisterViaOAuth2Command command, CancellationToken ct)
    {
        var (error, steamUserIdOrNull, queries) = await ConfirmAsync(command, ct);
        if (error is not null)
            return error;
        var steamUserId = steamUserIdOrNull!.Value;

        if (await integrationService.HasIntegration(steamUserId, ct))
            return new FailureException(AlreadyRegisteredMessage);

        var userInfo = await steamAPIClient.GetUserInfoAsync(steamUserId, ct)
            .OrThrowFailureAsync("Failed to get user info!");

        var ownedTenants = await steamOwnershipService.GetOwnedTenantsAsync(queries, ct);

        var user = await integrationService.RegisterUserAsync(userInfo.Username, command.Email, userInfo.Id,
            SteamConfiguration.Create(userInfo.Id, userInfo.Username, queries),
            SerializerContext.Default.SteamConfiguration, ownedTenants, ct);
        if (user is null)
            return new FailureException(AlreadyRegisteredMessage);

        return await userInfoProvider.IssueTokenResponseAsync(user.Id, user.Username ?? userInfo.Username, userInfo.AvatarUrl, AuthenticationProviderType.Steam, ct);
    }

    private async Task<(DomainException? Error, SteamUserId? SteamUserId, Dictionary<string, string> Queries)> ConfirmAsync(RegisterViaOAuth2Command command, CancellationToken ct)
    {
        if (command.RegistrationTicket is null)
        {
            var (error, steamUserId) = await steamOwnershipService.ConfirmIdentityAsync(command.Queries, ct);
            return (error, steamUserId, command.Queries);
        }

        if (registrationTicketStore.Consume(command.RegistrationTicket) is not { } ticket)
            return (new FailureException("This Steam sign-in has expired. Sign in with Steam again."), null, command.Queries);

        return (null, ticket.SteamUserId, ticket.Queries);
    }
}
