using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.NexusMods.HttpClients;

public enum NexusModsModUpdatePeriod
{
    Day,
    Week,
    Month,
}

public interface INexusModsApiClient
{
    Task<CredentialCheck<NexusModsValidateResponse>> ValidateAPIKeyAsync(NexusModsApiKey apiKey, CancellationToken ct);
    Task<NexusModsModInfoResponse?> GetModAsync(NexusModsGameDomain gameDomain, NexusModsModId modId, NexusModsApiKey apiKey, CancellationToken ct);
    Task<NexusModsUpdatedModsResponse[]?> GetAllModUpdatesAsync(NexusModsGameDomain gameDomain, NexusModsModUpdatePeriod period, NexusModsApiKey apiKey, CancellationToken ct);

    // Signed, short-lived links to the file as it was uploaded. Requires a premium key; the mirrors are interchangeable.
    Task<ProviderFetch<NexusModsDownloadLinkResponse[]>> GetModFileLinksAsync(NexusModsGameDomain gameDomain, NexusModsModId modId, NexusModsFileId fileId, NexusModsApiKey apiKey, CancellationToken ct);
}