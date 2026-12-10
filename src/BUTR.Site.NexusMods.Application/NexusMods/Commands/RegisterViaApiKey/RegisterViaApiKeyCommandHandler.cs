using BUTR.Site.NexusMods.Application.AppUser.Services;
using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.Commands;
using BUTR.Site.NexusMods.Application.NexusMods.HttpClients;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Authentication;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Exceptions;
using BUTR.Site.NexusMods.Domain.Results;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.NexusMods.Commands.RegisterViaApiKey;

internal sealed class RegisterViaApiKeyCommandHandler(
    [FromKeyedServices(IntegrationType.NexusMods)] IIntegrationService integrationService,
    INexusModsApiClient nexusModsApiClient,
    IUserInfoProvider userInfoProvider) : IAppCommandHandler<RegisterViaApiKeyCommand, TokenResponse>
{
    internal const string AlreadyRegisteredMessage = "An account with this Nexus Mods account already exists. Please sign in instead.";

    public async ValueTask<Result<TokenResponse?>> Handle(RegisterViaApiKeyCommand command, CancellationToken ct)
    {
        var validation = await nexusModsApiClient.ValidateAPIKeyAsync(command.ApiKey, ct);
        if (validation.Value is not { } userInfo)
            return new FailureException("Failed to get user info!");

        if (await integrationService.HasIntegration(userInfo.UserId, ct))
            return new FailureException(AlreadyRegisteredMessage);

        var email = string.IsNullOrWhiteSpace(command.Email) ? userInfo.EMail.Value : command.Email;

        var user = await integrationService.RegisterUserAsync(userInfo.Name.Value, email, userInfo.UserId,
            NexusModsConfiguration.FromApiKey(userInfo), SerializerContext.Default.NexusModsConfiguration, [], ct);
        if (user is null)
            return new FailureException(AlreadyRegisteredMessage);

        return await userInfoProvider.IssueTokenResponseAsync(user.Id, user.Username ?? userInfo.Name.Value, userInfo.ProfileUrl, AuthenticationProviderType.NexusMods, ct);
    }
}
