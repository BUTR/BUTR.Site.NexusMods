using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = NexusModsUserName;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct NexusModsUserName : IHasDefaultValue<TType>, IHasMaxLength
{
    public static readonly TType Empty = new(string.Empty);

    public static TType DefaultValue => Empty;

    public static int MaxLength => 128;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);

    public static bool TryParseUrl(string urlRaw, out TType username)
    {
        username = DefaultValue;

        if (!Uri.TryCreate(urlRaw, UriKind.Absolute, out var url))
            return false;

        if (!urlRaw.Contains("nexusmods.com/profile/", StringComparison.OrdinalIgnoreCase))
            return false;

        if (url.LocalPath.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) is not [_, var usernameRaw, ..])
            return false;

        username = From(usernameRaw);
        return true;
    }
}