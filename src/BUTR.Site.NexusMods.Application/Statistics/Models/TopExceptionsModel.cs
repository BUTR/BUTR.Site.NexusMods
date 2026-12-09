using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Statistics.Models;

public sealed record TopExceptionsGroupModel(ExceptionTypeId Type, long Count, decimal Percentage);

public sealed record TopExceptionsModel
{
    public required long Total { get; init; }
    public required TopExceptionsGroupModel[] Items { get; init; }
}