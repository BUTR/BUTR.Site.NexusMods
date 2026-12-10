using BUTR.Site.NexusMods.Parsing.Contracts;

namespace BUTR.Site.NexusMods.Parsing.ModuleManifests;

/// <summary>A file's manifests cost more than <see cref="ManifestParseBudget"/> allows; the file is recorded as failed.</summary>
public sealed class ManifestParseBudgetExceededException(string message) : Exception(message);

/// <summary>
/// Per-file limits on the manifest entries an archive walk hands to parsers. Parsers are synchronous and cannot be
/// cancelled, so the limits are enforced on the entry streams, between reads. A file read from several sources carries
/// what the earlier ones spent in <c>spent</c>.
/// </summary>
internal sealed class ManifestParseBudget(TimeProvider timeProvider, int maxEntries = ManifestParseBudget.MaxEntries, long maxBytes = ManifestParseBudget.MaxBytes, TimeSpan? maxParseTime = null, ParseBudgetUsage? spent = null)
{
    // Modpacks bundle a few hundred manifests; for BepInEx every .dll counts.
    public const int MaxEntries = 2000;

    // Sixteen entries at the largest size a buffered parser accepts.
    public const long MaxBytes = 16 * ManifestSizeLimits.Assembly;

    // Time spent while parsers hold entries open, not the walk between them.
    public static readonly TimeSpan MaxParseTime = TimeSpan.FromMinutes(5);

    private readonly TimeProvider _timeProvider = timeProvider;
    private readonly TimeSpan _maxParseTime = maxParseTime ?? MaxParseTime;
    // Carried-over usage comes from the caller; clamped so a bogus value cannot overflow the counters.
    private int _entries = Math.Clamp(spent?.Entries ?? 0, 0, int.MaxValue / 2);
    private long _bytes = Math.Clamp(spent?.Bytes ?? 0, 0, long.MaxValue / 2);
    private TimeSpan _spent = TimeSpan.FromMilliseconds(Math.Clamp(spent?.ParseTimeMilliseconds ?? 0, 0, (long) TimeSpan.FromDays(1).TotalMilliseconds));

    public ParseBudgetUsage Spent => new(_entries, _bytes, (long) _spent.TotalMilliseconds);

    /// <summary>Counts one more manifest entry and opens it through the byte and time limits.</summary>
    public Stream Open(Func<Stream> openEntry)
    {
        if (++_entries > maxEntries)
            throw new ManifestParseBudgetExceededException($"The file has more than {maxEntries} manifest entries.");
        ThrowIfOverTime(TimeSpan.Zero);
        return new BudgetedStream(openEntry(), this, _timeProvider.GetTimestamp());
    }

    private void ThrowIfOverTime(TimeSpan current)
    {
        if (_spent + current > _maxParseTime)
            throw new ManifestParseBudgetExceededException($"Parsing the file's manifests took longer than {_maxParseTime.TotalSeconds:0} seconds.");
    }

    private void Count(int read)
    {
        _bytes += read;
        if (_bytes > maxBytes)
            throw new ManifestParseBudgetExceededException($"The file's manifests are larger than {maxBytes} bytes in total.");
    }

    private sealed class BudgetedStream(Stream inner, ManifestParseBudget budget, long opened) : Stream
    {
        private bool _closed;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            budget.ThrowIfOverTime(budget._timeProvider.GetElapsedTime(opened));
            var read = inner.Read(buffer);
            budget.Count(read);
            return read;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_closed)
            {
                _closed = true;
                budget._spent += budget._timeProvider.GetElapsedTime(opened);
                inner.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
