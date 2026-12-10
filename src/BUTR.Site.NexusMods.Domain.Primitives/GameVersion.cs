using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = GameVersion;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct GameVersion : IHasMaxLength
{
    public static int MaxLength => 64;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);
}