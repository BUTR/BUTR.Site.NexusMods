using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = ModuleVersion;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct ModuleVersion : IHasMaxLength
{
    public static int MaxLength => 64;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);
}