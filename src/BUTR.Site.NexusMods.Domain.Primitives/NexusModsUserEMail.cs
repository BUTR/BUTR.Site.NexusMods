using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = NexusModsUserEMail;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct NexusModsUserEMail : IHasDefaultValue<TType>, IHasMaxLength
{
    public static readonly TType Empty = new(string.Empty);

    public static TType DefaultValue => Empty;

    public static int MaxLength => 320;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);
}