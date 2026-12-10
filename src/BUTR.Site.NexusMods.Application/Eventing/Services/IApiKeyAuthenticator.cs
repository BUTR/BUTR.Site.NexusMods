using BUTR.Site.NexusMods.Domain.Primitives;

using System.Threading;
using System.Threading.Tasks;

namespace BUTR.Site.NexusMods.Application.Eventing.Services;

public interface IApiKeyAuthenticator
{
    Task<AppUserId?> AuthenticateAsync(string rawKey, CancellationToken ct);

    void Invalidate(string keyPrefix);
}