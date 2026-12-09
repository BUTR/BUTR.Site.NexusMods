using BUTR.Site.NexusMods.Domain.Entities;
using BUTR.Site.NexusMods.Domain.Primitives;
using BUTR.Site.NexusMods.Domain.Repository;

using Microsoft.EntityFrameworkCore;

namespace BUTR.Site.NexusMods.Application.AppUser;

internal static class UserMetadataVersionExtensions
{
    public static async Task BumpMetadataVersionAsync(this IUnitOfWrite unitOfWrite, AppUserId userId, CancellationToken ct)
    {
        var user = await unitOfWrite.Query<AppUserEntity>().FirstOrDefaultAsync(x => x.Id == userId, ct);
        user?.BumpMetadataVersion();
    }
}