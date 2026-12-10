using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = ModId;
using TValueType = Guid;

[ValueObject<TValueType>]
public readonly partial record struct ModId : IHasDefaultValue<TType>
{
    public static readonly TType None = new(Guid.Empty);

    public static TType DefaultValue => None;
}