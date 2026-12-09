using BUTR.Site.NexusMods.Domain.Primitives;

using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Application.Steam.Models;

public sealed record SteamUserInfoModel(SteamUserId Id, string Username, string AvatarUrl);