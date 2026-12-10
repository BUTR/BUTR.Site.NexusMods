using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = CrashReportVersion;
using TValueType = Byte;

[ValueObject<TValueType>]
public readonly partial record struct CrashReportVersion;