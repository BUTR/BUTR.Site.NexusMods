using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.NexusMods.HttpClients;

public interface INexusModsApiV3Client
{
    Task<IReadOnlyDictionary<NexusModsModId, NexusModsModBatchResponse>?> GetModsBatchAsync(int gameId, IReadOnlyCollection<NexusModsModId> modIds, NexusModsApiKey apiKey, CancellationToken ct);
    Task<IReadOnlyList<NexusModsModFile>?> GetModFilesAsync(int gameId, NexusModsModId modId, NexusModsApiKey apiKey, CancellationToken ct);
    Task<IReadOnlyList<NexusModsModFileVersion>?> GetModFileVersionsAsync(string modFileId, NexusModsApiKey apiKey, CancellationToken ct);
    Task<ProviderFetch<NexusModsRepackedDownloadResponse>> GetRepackedDownloadLinkAsync(NexusModsModFileVersionId versionId, NexusModsApiKey apiKey, CancellationToken ct);
}