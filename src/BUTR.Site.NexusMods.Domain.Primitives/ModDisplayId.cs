using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = ModDisplayId;
using TValueType = Int64;

[ValueObject<TValueType>]
public readonly partial record struct ModDisplayId : IHasDefaultValue<TType>
{
    public static readonly TType None = new(0);

    public static TType DefaultValue => None;
}