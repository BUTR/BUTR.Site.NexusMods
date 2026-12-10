using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = AppUserId;
using TValueType = Guid;

[ValueObject<TValueType>]
public readonly partial record struct AppUserId : IHasDefaultValue<TType>
{
    public static readonly TType None = new(Guid.Empty);

    public static TType DefaultValue => None;
}