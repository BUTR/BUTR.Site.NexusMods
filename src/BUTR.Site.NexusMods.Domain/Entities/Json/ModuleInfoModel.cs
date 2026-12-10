namespace BUTR.Site.NexusMods.Domain.Entities.Json;

public sealed record ModuleInfoModel
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required bool IsOfficial { get; init; }
    public required string Version { get; init; }
    public required bool IsSingleplayerModule { get; init; }
    public required bool IsMultiplayerModule { get; init; }
    public required bool IsServerModule { get; init; }
    public required string Url { get; init; }
    public required string UpdateInfo { get; init; }
    public required DependentModuleModel[] DependentModuleMetadatas { get; init; }
    public required SubModuleInfoModel[] SubModules { get; init; }
}