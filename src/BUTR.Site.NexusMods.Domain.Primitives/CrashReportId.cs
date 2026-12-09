using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = CrashReportId;
using TValueType = Guid;

[ValueObject<TValueType>]
public readonly partial record struct CrashReportId : IVogen<TType, TValueType>, IHasRandomValueGenerator<TType, TValueType, Random>
{
    public static TType NewRandomValue(Random? random) => From(TValueType.CreateVersion7());
}