namespace Dispatch.UnitTests.Fakes;

/// <summary>A clock that only moves when somebody waits. Every wait then ends at once.</summary>
internal sealed class InstantTimeProvider(DateTimeOffset now = default) : TimeProvider
{
    private DateTimeOffset now = now;

    /// <summary>How long every wait should have been, oldest first.</summary>
    public List<TimeSpan> Waits { get; } = [];

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override DateTimeOffset GetUtcNow() => now;

    public override long GetTimestamp() => now.Ticks;

    /// <summary>Lets time pass without a wait, such as while something slow runs.</summary>
    public void Advance(TimeSpan time) => now += time;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        Waits.Add(dueTime);
        Advance(dueTime);
        return base.CreateTimer(callback, state, TimeSpan.Zero, period);
    }
}
