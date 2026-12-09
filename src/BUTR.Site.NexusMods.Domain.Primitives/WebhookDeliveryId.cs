using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = WebhookDeliveryId;
using TValueType = Guid;

[ValueObject<TValueType>]
public readonly partial record struct WebhookDeliveryId : IVogen<TType, TValueType>, IHasRandomValueGenerator<TType, TValueType, Random>
{
    public static TType NewRandomValue(Random? random) => From(TValueType.CreateVersion7());
}