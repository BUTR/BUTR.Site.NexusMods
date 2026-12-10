using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = ApiKeyId;
using TValueType = Guid;

[ValueObject<TValueType>]
public readonly partial record struct ApiKeyId : IVogen<TType, TValueType>, IHasRandomValueGenerator<TType, TValueType, Random>
{
    public static TType NewRandomValue(Random? random) => From(TValueType.CreateVersion7());
}