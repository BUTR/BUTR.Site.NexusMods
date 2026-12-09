using BUTR.Site.NexusMods.Application.Authentication.Models;

using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Server.Utils;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(byte))]
[JsonSerializable(typeof(UserTypedMetadata))]
[JsonSerializable(typeof(AppTokenData))]
[JsonSerializable(typeof(Dictionary<string, string>))]
internal sealed partial class SerializerContext : JsonSerializerContext;