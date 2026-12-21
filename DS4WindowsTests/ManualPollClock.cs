using System.Threading.Channels;

namespace DS4WindowsTests;

/// <summary>
/// Drives one polling loop. Waiting for its next delay proves the preceding
/// poll finished. Wall time is used only to catch a stalled test.
/// </summary>
internal sealed class ManualPollClock : TimeProvider
{
    private readonly Channel<Delay> pending = Channel.CreateUnbounded<Delay>();
    private long timestamp;

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() => Interlocked.Read(ref timestamp);

    public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
    {
        if (period != Timeout.InfiniteTimeSpan || dueTime <= TimeSpan.Zero)
            throw new NotSupportedException("Only positive one-shot polling delays are supported.");
        var delay = new Delay(callback, state, dueTime);
        pending.Writer.TryWrite(delay);
        return delay;
    }

    internal async Task WaitForPollAsync()
    {
        // A service restart cancels its last delay. Only advance a live poll.
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (await pending.Reader.WaitToReadAsync(deadline.Token))
        {
            if (pending.Reader.TryPeek(out var delay) && delay.Active) return;
            pending.Reader.TryRead(out _);
        }
    }

    internal async Task AdvanceAsync(TimeSpan? elapsed = null)
    {
        await WaitForPollAsync();
        Assert.IsTrue(pending.Reader.TryRead(out var delay));
        var advance = elapsed ?? delay.Interval;
        Assert.IsTrue(advance >= delay.Interval);
        Interlocked.Add(ref timestamp, advance.Ticks);
        delay.Fire();
    }

    private sealed class Delay(TimerCallback callback, object state, TimeSpan interval) : ITimer
    {
        private TimerCallback onTick = callback;
        internal TimeSpan Interval => interval;
        internal bool Active => Volatile.Read(ref onTick) != null;
        internal void Fire() => Interlocked.Exchange(ref onTick, null)?.Invoke(state);
        public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException();
        public void Dispose() => Interlocked.Exchange(ref onTick, null);
        public ValueTask DisposeAsync() { Dispose(); return ValueTask.CompletedTask; }
    }
}
