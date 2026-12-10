using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = ModuleManifestHash;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct ModuleManifestHash : IHasMaxLength
{
    public static int MaxLength => 128;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);
}