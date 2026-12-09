using BUTR.CrashReport.Models;

using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Server.CrashReport.v13;

[JsonSourceGenerationOptions(
    PropertyNameCaseInsensitive = true,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(ModuleModel))]
[JsonSerializable(typeof(StoredReport))]
internal sealed partial class SerializerContext : JsonSerializerContext;