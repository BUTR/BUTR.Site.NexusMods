using BUTR.Site.NexusMods.Querying.Paging;
using BUTR.Site.NexusMods.Server.Models.API;

using Microsoft.AspNetCore.Mvc;

using System.Text.Json.Serialization;

namespace BUTR.Site.NexusMods.Server.ApiResults;

public record ApiResultPagingStreamSchema<TValue> : IStreamingSchema
{
    [JsonPropertyOrder(0)]
    public required ProblemDetails Error { get; init; }
    [JsonPropertyOrder(1)]
    public required PagingMetadata Metadata { get; init; }
    [JsonPropertyOrder(2)]
    public required TValue[] Items { get; init; }
    [JsonPropertyOrder(3)]
    public required PagingAdditionalMetadata AdditionalMetadata { get; init; }
}