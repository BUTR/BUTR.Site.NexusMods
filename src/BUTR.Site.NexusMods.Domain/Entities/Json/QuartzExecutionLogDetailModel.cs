namespace BUTR.Site.NexusMods.Domain.Entities.Json;

public sealed record QuartzExecutionLogDetailModel
{
    public required string? ExecutionDetails { get; init; }

    public required int? ErrorCode { get; init; }
    public required string? ErrorStackTrace { get; init; }
    public required string? ErrorHelpLink { get; init; }
}