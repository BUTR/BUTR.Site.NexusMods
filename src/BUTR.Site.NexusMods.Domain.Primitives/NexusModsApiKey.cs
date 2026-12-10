using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = NexusModsApiKey;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct NexusModsApiKey : IHasDefaultValue<TType>, IHasMaxLength
{
    public static readonly TType None = new(string.Empty);

    public static NexusModsApiKey DefaultValue => None;

    public static int MaxLength => 512;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);
}