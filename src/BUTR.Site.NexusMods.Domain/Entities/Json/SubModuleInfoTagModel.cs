namespace BUTR.Site.NexusMods.Domain.Entities.Json;

public sealed record SubModuleInfoTagModel
{
    public required string Key { get; init; }
    public required string[] Value { get; init; }
}