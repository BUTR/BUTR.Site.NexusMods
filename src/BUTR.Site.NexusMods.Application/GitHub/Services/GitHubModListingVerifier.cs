using BUTR.Site.NexusMods.Application.GitHub.HttpClients;
using BUTR.Site.NexusMods.Application.Mod.Services;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Application.Shared.Services;
using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.DependencyInjection;

namespace BUTR.Site.NexusMods.Application.GitHub.Services;

internal sealed class GitHubModListingVerifier(
    ICurrentUserService userService,
    [FromKeyedServices(IntegrationType.GitHub)] IIntegrationService integrationService,
    IGitHubAPIClient gitHubAPIClient) : IModListingVerifier
{
    public async Task<ModListingVerification> VerifyAsync(ModProviderModId providerModId, CancellationToken ct)
    {
        if (userService.GitHubUserId is not { } gitHubUserId)
            return ModListingVerification.NotFound;

        var (integration, configuration) = await integrationService.GetData(IntegrationUserId.From(gitHubUserId), SerializerContext.Default.GitHubConfiguration, ct);
        if (integration is null || configuration is null)
            return ModListingVerification.NotFound;

        var repo = GitHubRepositoryId.IsNumeric(providerModId.Value)
            ? await gitHubAPIClient.GetRepositoryByIdAsync(configuration.AccessToken, long.Parse(providerModId.Value), ct)
            : await gitHubAPIClient.GetRepositoryAsync(configuration.AccessToken, GitHubRepositoryId.From(providerModId.Value), ct);
        if (repo is null)
            return ModListingVerification.NotFound;

        return new ModListingVerification(true, repo.CanManage, ModName.From(repo.FullName), ModProviderModId.From(repo.Id.ToString()));
    }
}