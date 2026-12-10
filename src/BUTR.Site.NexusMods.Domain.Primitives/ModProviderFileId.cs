using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = ModProviderFileId;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct ModProviderFileId : IHasDefaultValue<TType>, IHasMaxLength
{
    public static readonly TType Empty = new(string.Empty);

    public static TType DefaultValue => Empty;

    // A number, a guid and a slug all fit comfortably; doubles the 36-char guid worst case for headroom.
    public static int MaxLength => 64;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);
}