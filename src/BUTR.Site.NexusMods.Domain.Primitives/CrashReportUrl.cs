using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = CrashReportUrl;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct CrashReportUrl : IHasMaxLength
{
    public static int MaxLength => 2048;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);

    public static TType From(Uri uri) => From(uri.ToString());
}