using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.NexusModsMod.Models;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Parsing.Contracts;

namespace BUTR.Site.NexusMods.Application.NexusModsMod.Services;

internal interface INexusModsModFileParser
{
    IAsyncEnumerable<NexusModsModFileParserResult> GetModuleManifestsAsync(ManifestFormat format, NexusModsGameDomain gameDomain, NexusModsModId modId, IEnumerable<NexusModsModFileVersion> files, NexusModsApiKey apiKey, CancellationToken ct);
}