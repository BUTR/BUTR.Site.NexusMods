using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = NexusModsUserId;
using TValueType = Int32;

[ValueObject<TValueType>]
public readonly partial record struct NexusModsUserId : IHasDefaultValue<TType>
{
    public static readonly TType None = new(0);

    public static TType DefaultValue => None;

    public static TType From(uint id) => From(checked((TValueType) id));
}