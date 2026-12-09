using BUTR.Site.NexusMods.Application.CrashReport.Models;
using BUTR.Site.NexusMods.Application.Shared;
using BUTR.Site.NexusMods.Domain.Primitives;

using Microsoft.Extensions.Logging;

using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace BUTR.Site.NexusMods.Application.CrashReport.HttpClients;

internal sealed partial class CrashReporterClient : ICrashReporterClient
{
    private sealed record GetNewCrashReportsRequest(string DateTime);

    [JsonSerializable(typeof(GetNewCrashReportsRequest))]
    [JsonSerializable(typeof(JsonElement))]
    private sealed partial class CrashReporterSerializerContext : JsonSerializerContext;

    private const long MaxContentLength = CrashReportLimits.MaxContentLength;

    private readonly HttpClient _httpClient;
    private readonly ILogger _logger;

    public CrashReporterClient(HttpClient httpClient, ILogger<CrashReporterClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    private void ThrowOnListingFailure(HttpResponseMessage response, string operation)
    {
        _logger.LogError("Crash-reporter {Operation} request failed with status {StatusCode}", operation, response.StatusCode);
        throw new HttpRequestException($"Crash-reporter {operation} request failed with status {(int) response.StatusCode}.");
    }

    // The report's bytes as served: parsing reads UTF-8, so a large report is never held as a string here.
    private static async Task<byte[]?> ReadCappedBytesAsync(HttpContent content, CancellationToken ct)
    {
        if (content.Headers.ContentLength is > MaxContentLength)
            return null;

        await using var stream = await content.ReadAsStreamAsync(ct);
        using var buffer = new MemoryStream((int) (content.Headers.ContentLength ?? 0));
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > MaxContentLength)
                return null;
            buffer.Write(chunk, 0, read);
        }

        return buffer.Length == buffer.Capacity ? buffer.GetBuffer() : buffer.ToArray();
    }

    public Task<byte[]?> GetCrashReportAsync(TenantId tenant, CrashReportFileId id, CancellationToken ct) =>
        GetCappedBytesAsync($"{tenant}/{Uri.EscapeDataString(id.Value)}.html", ct);

    public Task<byte[]?> GetCrashReportJsonAsync(TenantId tenant, CrashReportFileId id, CancellationToken ct) =>
        GetCappedBytesAsync($"{tenant}/{Uri.EscapeDataString(id.Value)}.json", ct);

    public IAsyncEnumerable<CrashReportFileId> GetAllFilenamesAsync(TenantId tenant, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"{tenant}/getallfilenames");
        return GetJsonStreamAsync(request, SerializerContext.Default.CrashReportFileId, ValidateFileId, "getallfilenames", ct);
    }

    public IAsyncEnumerable<CrashReportFileMetadata> GetNewCrashReportMetadatasAsync(TenantId tenant, DateTime dateTime, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"{tenant}/getnewcrashreports")
        {
            Content = JsonContent.Create(new GetNewCrashReportsRequest(dateTime.ToString("o")), CrashReporterSerializerContext.Default.GetNewCrashReportsRequest),
        };
        return GetJsonStreamAsync(request, SerializerContext.Default.CrashReportFileMetadata, ValidateMetadata, "getnewcrashreports", ct);
    }

    public IAsyncEnumerable<CrashReportFileMetadata> GetCrashReportMetadatasAsync(TenantId tenant, IEnumerable<CrashReportFileId> filenames, CancellationToken ct)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"{tenant}/getmetadata")
        {
            Content = JsonContent.Create(filenames, SerializerContext.Default.IEnumerableCrashReportFileId),
        };
        return GetJsonStreamAsync(request, SerializerContext.Default.CrashReportFileMetadata, ValidateMetadata, "getmetadata", ct);
    }

    private async Task<byte[]?> GetCappedBytesAsync(string requestUri, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, requestUri);

        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode) return null;

        return await ReadCappedBytesAsync(response.Content, ct);
    }

    private async IAsyncEnumerable<T> GetJsonStreamAsync<T>(HttpRequestMessage request, JsonTypeInfo<T> typeInfo, Func<T, string?> validate, string operation, [EnumeratorCancellation] CancellationToken ct)
    {
        using (request)
        {
            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            if (!response.IsSuccessStatusCode) ThrowOnListingFailure(response, operation);

            // Entries are mapped one by one: a single malformed entry must not stop ingest for the whole listing.
            var index = -1;
            await foreach (var element in response.Content.ReadFromJsonAsAsyncEnumerable(CrashReporterSerializerContext.Default.JsonElement, ct))
            {
                index++;
                if (TryMapEntry(element, typeInfo, validate, operation, index, out var entry))
                    yield return entry;
            }
        }
    }

    private bool TryMapEntry<T>(JsonElement element, JsonTypeInfo<T> typeInfo, Func<T, string?> validate, string operation, int index, out T value)
    {
        value = default!;
        if (element.ValueKind == JsonValueKind.Null)
            return false;

        string? reason;
        try
        {
            var entry = element.Deserialize(typeInfo);
            reason = entry is null ? "null entry" : validate(entry);
            if (reason is null)
                value = entry!;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            reason = e.GetBaseException().Message;
        }

        if (reason is null)
            return true;

        _logger.LogWarning("Skipping crash-reporter {Operation} entry {Index}: {Reason}", operation, index, reason);
        return false;
    }

    internal static string? ValidateFileId(CrashReportFileId fileId) =>
        !fileId.IsInitialized() || string.IsNullOrWhiteSpace(fileId.Value) ? "missing file id" : null;

    internal static string? ValidateMetadata(CrashReportFileMetadata metadata) =>
        ValidateFileId(metadata.FileId)
        ?? (!metadata.CrashReportId.IsInitialized() ? "missing report id" : null)
        ?? (metadata.Date == default ? "missing date" : null);
}
