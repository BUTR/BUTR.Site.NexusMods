using RateLimiter;

namespace BUTR.Site.NexusMods.Application.NexusMods;

public sealed class BlockUntilDateConstraint : IAwaitableConstraint
{
    private class DummyDisposable : IDisposable
    {
        public void Dispose() { }
    }

    private readonly DateTime _blockUntil;
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public BlockUntilDateConstraint(DateTime blockUntil)
    {
        _blockUntil = blockUntil;
    }

    public async Task<IDisposable> WaitForReadiness(CancellationToken ct)
    {
        await _semaphore.WaitAsync(ct);
        try
        {
            // UtcNow matches how the reset time is derived from the X-RL-*-Reset header; DateTime.Now would skew the
            // wait by the machine's UTC offset.
            var timeToWait = _blockUntil - DateTime.UtcNow;
            if (timeToWait > TimeSpan.Zero)
                await Task.Delay(timeToWait, ct);
            return new DummyDisposable();
        }
        finally
        {
            // Released on every path; an early return here would leak the semaphore and deadlock the limiter.
            _semaphore.Release();
        }
    }

    public IAwaitableConstraint Clone() => new BlockUntilDateConstraint(_blockUntil);
}