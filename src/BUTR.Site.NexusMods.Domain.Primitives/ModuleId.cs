using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = ModuleId;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct ModuleId : IHasMaxLength
{
    public static int MaxLength => 256;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);
}