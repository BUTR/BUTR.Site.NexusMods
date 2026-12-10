using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.Discord.Models;
using BUTR.Site.NexusMods.Application.Eventing.Models;
using BUTR.Site.NexusMods.Application.NexusMods.Models;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Domain.Primitives;

using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Application.Shared;

[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
// Vogen converters read their underlying primitive's metadata; the manifest types that used to make int reachable moved out.
[JsonSerializable(typeof(byte))]
[JsonSerializable(typeof(int))]
[JsonSerializable(typeof(long))]
[JsonSerializable(typeof(string))]
[JsonSerializable(typeof(AppTokenData))]
[JsonSerializable(typeof(UserTypedMetadata))]
[JsonSerializable(typeof(CrashReportFileId))]
[JsonSerializable(typeof(CrashReportEventData))]
[JsonSerializable(typeof(CrashReportFileMetadata))]
[JsonSerializable(typeof(IEnumerable<CrashReportFileId>))]
[JsonSerializable(typeof(IReadOnlyList<DiscordGlobalMetadata>))]
[JsonSerializable(typeof(NexusModsValidateResponse))]
[JsonSerializable(typeof(NexusModsConfiguration))]
[JsonSerializable(typeof(SteamConfiguration))]
[JsonSerializable(typeof(DiscordConfiguration))]
[JsonSerializable(typeof(GOGConfiguration))]
[JsonSerializable(typeof(GitHubConfiguration))]
internal sealed partial class SerializerContext : JsonSerializerContext;