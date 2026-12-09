using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = ModProviderUserId;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct ModProviderUserId : IHasMaxLength
{
    public static int MaxLength => 256;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);

    public static implicit operator TType(NexusModsUserId modId) => From(modId.Value.ToString());
    public static implicit operator TType(SteamUserId modId) => From(modId.Value);

    public static readonly TType None = new("0");
}