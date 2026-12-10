using BUTR.Site.NexusMods.Domain.Primitives;

using System.Diagnostics.CodeAnalysis;

namespace BUTR.Site.NexusMods.Application.AppUser.Services;

public sealed record UserTokenState(int MetadataVersion, int TokenGeneration, IReadOnlySet<Guid> RevokedTokenUids);

public interface IUserTokenStateCache
{
    bool TryGet(AppUserId userId, [NotNullWhen(true)] out UserTokenState? state);
    void Set(AppUserId userId, UserTokenState state);
    void Invalidate(AppUserId userId);
}