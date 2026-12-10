using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = ModName;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct ModName : IHasDefaultValue<TType>, IHasMaxLength
{
    public static readonly TType None = new(string.Empty);

    public static TType DefaultValue => None;

    public static int MaxLength => 512;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);
}