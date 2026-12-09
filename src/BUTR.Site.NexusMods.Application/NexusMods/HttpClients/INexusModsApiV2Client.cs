using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.NexusMods.HttpClients;

public interface INexusModsApiV2Client
{
    Task<NexusModsUserModsResponse?> GetUserModsAsync(NexusModsUserId uploaderId, int? gameId, int offset, int count, NexusModsApiKey apiKey, CancellationToken ct);
}