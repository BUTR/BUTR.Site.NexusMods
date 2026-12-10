using BUTR.Site.NexusMods.Domain.Primitives.Extensions;

using Vogen;

namespace BUTR.Site.NexusMods.Domain.Primitives;

using TType = ExceptionTypeId;
using TValueType = String;

[ValueObject<TValueType>]
public readonly partial record struct ExceptionTypeId : IHasMaxLength
{
    public static int MaxLength => 512;

    private static Validation Validate(TValueType value) => VogenValidations.MaxLength(value, MaxLength);

    public static readonly TType None = new("");

    public static bool TryParseFromException(TValueType exception, out TType value)
    {
        Span<Range> dest = stackalloc Range[32];
        ReadOnlySpan<char> lastTypeLine = default;
        foreach (ReadOnlySpan<char> line in exception.SplitLines())
        {
            var count = line.Split(dest, ':');
            if (count != 2) continue;
            var firstPart = line[dest[0]].Trim();
            var secondPart = line[dest[1]].Trim();
            if (firstPart is "Type")
                lastTypeLine = secondPart;
        }

        if (lastTypeLine.Length > 0)
        {
            value = From(lastTypeLine.ToString());
            return true;
        }

        value = From("");
        return false;
    }
}