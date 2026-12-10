using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = EventId;
using TValueType = Guid;

[ValueObject<TValueType>]
public readonly partial record struct EventId : IVogen<TType, TValueType>, IHasRandomValueGenerator<TType, TValueType, Random>
{
    public static TType NewRandomValue(Random? random) => From(TValueType.CreateVersion7());
}