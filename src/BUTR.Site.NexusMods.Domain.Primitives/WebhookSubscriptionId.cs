using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = WebhookSubscriptionId;
using TValueType = Guid;

[ValueObject<TValueType>]
public readonly partial record struct WebhookSubscriptionId;