using BUTR.Site.NexusMods.Application.AppUser.Commands.SetUserRole;
using BUTR.Site.NexusMods.Application.AppUser.Models;
using BUTR.Site.NexusMods.Application.Authentication.Models;
using BUTR.Site.NexusMods.Application.CrashReport.Commands.UpdateCrashReport;
using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.Discord.Commands.AddDiscordToUser;
using BUTR.Site.NexusMods.Application.Discord.Commands.UpdateDiscordMetadata;
using BUTR.Site.NexusMods.Application.Discord.Models;
using BUTR.Site.NexusMods.Application.GitHub.Commands.AddGitHubToUser;
using BUTR.Site.NexusMods.Application.GitHub.Models;
using BUTR.Site.NexusMods.Application.GOG.Commands.AddGOGToUser;
using BUTR.Site.NexusMods.Application.GOG.Models;
using BUTR.Site.NexusMods.Application.Mod.Commands.AddModToModule;
using BUTR.Site.NexusMods.Application.Mod.Commands.RemoveModFromModule;
using BUTR.Site.NexusMods.Application.Mod.Models;
using BUTR.Site.NexusMods.Application.NexusModsMod.Models;
using BUTR.Site.NexusMods.Application.Shared.Models;
using BUTR.Site.NexusMods.Application.Statistics.Models;
using BUTR.Site.NexusMods.Application.Steam.Models;
using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Models.CompatibilityScore;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Querying.Paging;

using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Server;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(AddDiscordToUserCommand))]
[JsonSerializable(typeof(AddGitHubLinkCommand))]
[JsonSerializable(typeof(AddGOGToUserCommand))]
[JsonSerializable(typeof(AddModToModuleCommand))]
[JsonSerializable(typeof(AvailableModModel))]
[JsonSerializable(typeof(CompatibilityScoreModel))]
[JsonSerializable(typeof(CompatibilityScoreRequest))]
[JsonSerializable(typeof(CrashReportDiagnosticsModel))]
[JsonSerializable(typeof(DateTimeOffset))]
[JsonSerializable(typeof(DiscordOAuthUrlModel))]
[JsonSerializable(typeof(DiscordUserInfoModel))]
[JsonSerializable(typeof(GameVersion))]
[JsonSerializable(typeof(GitHubOAuthUrlModel))]
[JsonSerializable(typeof(GitHubUserInfoModel))]
[JsonSerializable(typeof(GOGOAuthUrlModel))]
[JsonSerializable(typeof(GOGUserInfoModel))]
[JsonSerializable(typeof(LinkedModByModuleModel))]
[JsonSerializable(typeof(LinkedModulesByModModel))]
[JsonSerializable(typeof(List<GameVersion>))]
[JsonSerializable(typeof(List<ModuleId>))]
[JsonSerializable(typeof(List<StatisticsCrashReportsPerDateModel>))]
[JsonSerializable(typeof(List<StatisticsInvolvedModuleScoresForGameVersionModel>))]
[JsonSerializable(typeof(List<TopExceptionsEntryModel>))]
[JsonSerializable(typeof(ManuallyLinkedModUsersModel))]
[JsonSerializable(typeof(ManuallyLinkedUserModulesModel))]
[JsonSerializable(typeof(ModsForModuleModel))]
[JsonSerializable(typeof(ModuleId))]
[JsonSerializable(typeof(NexusModsOAuthUrlModel))]
[JsonSerializable(typeof(OverviewLinkedModsModel))]
[JsonSerializable(typeof(Paging<AvailableModModel>))]
[JsonSerializable(typeof(Paging<LinkedModByModuleModel>))]
[JsonSerializable(typeof(Paging<LinkedModulesByModModel>))]
[JsonSerializable(typeof(Paging<ManuallyLinkedModUsersModel>))]
[JsonSerializable(typeof(Paging<ManuallyLinkedUserModulesModel>))]
[JsonSerializable(typeof(Paging<OverviewLinkedModsModel>))]
[JsonSerializable(typeof(Paging<QuartzExecutionLogEntity>))]
[JsonSerializable(typeof(Paging<UserCrashReportModel>))]
[JsonSerializable(typeof(ProfileModel))]
[JsonSerializable(typeof(QuartzExecutionLogEntity))]
[JsonSerializable(typeof(BUTR.Site.NexusMods.Server.Controllers.QuartzJobOutputModel))]
[JsonSerializable(typeof(List<string>))]
[JsonSerializable(typeof(RawNexusModsModModel))]
[JsonSerializable(typeof(RemoveModFromModuleCommand))]
[JsonSerializable(typeof(SetUserRoleCommand))]
[JsonSerializable(typeof(StatisticsCrashReportsPerDateModel))]
[JsonSerializable(typeof(StatisticsInvolvedModuleScoresForGameVersionModel))]
[JsonSerializable(typeof(SteamOpenIdUrlModel))]
[JsonSerializable(typeof(SteamUserInfoModel))]
[JsonSerializable(typeof(String))]
[JsonSerializable(typeof(TokenResponse))]
[JsonSerializable(typeof(TopExceptionsEntryModel))]
[JsonSerializable(typeof(UpdateCrashReportCommand))]
[JsonSerializable(typeof(UpdateDiscordMetadataCommand))]
[JsonSerializable(typeof(UserCrashReportModel))]
public partial class WebJsonSerializerContext : JsonSerializerContext;