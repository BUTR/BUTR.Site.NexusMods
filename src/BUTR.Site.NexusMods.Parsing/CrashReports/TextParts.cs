using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace BUTR.Site.NexusMods.Parsing.CrashReports;

/// <summary>
/// Interpolated text kept as its pieces and joined once at its final size. A report's exception text holds its largest
/// strings; a <see cref="System.Text.StringBuilder"/> would hold them once in its chunks and once more in the result.
/// </summary>
public sealed class TextParts
{
    private readonly List<string> _parts = [];

    public void Append([InterpolatedStringHandlerArgument("")] ref Handler handler) { }

    // The span overload sizes the result first; the enumerable one grows a buffer and copies it.
    public override string ToString() => string.Concat(CollectionsMarshal.AsSpan(_parts));

    [InterpolatedStringHandler]
    public readonly ref struct Handler
    {
        private readonly List<string> _parts;

        public Handler(int literalLength, int formattedCount, TextParts text) => _parts = text._parts;

        public void AppendLiteral(string value) => _parts.Add(value);

        // Interpolating null appends nothing, as with a StringBuilder.
        public void AppendFormatted(string? value)
        {
            if (value is not null)
                _parts.Add(value);
        }
    }
}
