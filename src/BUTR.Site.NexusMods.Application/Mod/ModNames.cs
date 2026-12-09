using BUTR.Site.NexusMods.Domain.Primitives;

namespace BUTR.Site.NexusMods.Application.Mod;

internal static class ModNames
{
    // A provider's title is not ours to reject: NUL is dropped (Postgres refuses it) and an overlong one is cut.
    public static ModName FromProvider(string? name)
    {
        var value = (name ?? string.Empty).Replace("\0", string.Empty, StringComparison.Ordinal);
        if (value.Length > ModName.MaxLength)
        {
            var length = ModName.MaxLength;
            if (char.IsHighSurrogate(value[length - 1]))
                length--;
            value = value[..length];
        }
        return ModName.From(value);
    }
}
