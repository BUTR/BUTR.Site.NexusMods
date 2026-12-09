using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Querying.Paging;

public sealed record Paging<T>
{
    [JsonIgnore]
    public long StartTime { get; init; }

    public required T[] Items { get; init; }

    public required PagingMetadata Metadata { get; init; }
}