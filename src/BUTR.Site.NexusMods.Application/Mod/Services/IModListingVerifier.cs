using BUTR.Site.NexusMods.Domain.Enums;
using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Mod.Services;

public interface IModListingVerifier
{
    Task<ModListingVerification> VerifyAsync(ModProviderModId providerModId, CancellationToken ct);
}

public sealed record ModListingVerification(bool Exists, bool OwnedByCaller, ModName Name, ModProviderModId? CanonicalProviderModId = null)
{
    public static readonly ModListingVerification NotFound = new(false, false, ModName.None);
}

public interface IModListingVerifierResolver
{
    /// <summary>Null when listings of <paramref name="providerType"/> cannot be verified.</summary>
    IModListingVerifier? Get(ModProviderType providerType);
}