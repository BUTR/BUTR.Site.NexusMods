using System.Net;

namespace BUTR.Site.NexusMods.Application.Shared.Models;

public static class CredentialCheckHttp
{
    public static async Task<CredentialCheck<T>> RefreshAsync<T>(
        HttpClient httpClient,
        Func<HttpRequestMessage> createRequest,
        Func<HttpContent, CancellationToken, Task<T?>> parse,
        CancellationToken ct) where T : class
    {
        try
        {
            using var request = createRequest();
            using var response = await httpClient.SendAsync(request, ct);
            if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                return CredentialCheck<T>.Invalid();
            if (!response.IsSuccessStatusCode)
                return CredentialCheck<T>.Transient();

            var value = await parse(response.Content, ct);
            return value is null ? CredentialCheck<T>.Transient() : CredentialCheck<T>.Valid(value);
        }
        catch (Exception)
        {
            return CredentialCheck<T>.Transient();
        }
    }
}