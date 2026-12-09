using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = CrashReportSavedViewId;
using TValueType = Guid;

[ValueObject<TValueType>]
public readonly partial record struct CrashReportSavedViewId;