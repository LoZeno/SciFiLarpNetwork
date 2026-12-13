namespace SciFiLarpNetwork.Backend.Tests.Integration.TestDoubles;

public sealed class AdjustableTimeProvider : TimeProvider
{
    private TimeSpan _offset;

    /// <summary>
    /// When set, every read of the clock waits until all participants have read it, so commands that read the
    /// clock between loading and saving are forced to overlap.
    /// </summary>
    public Barrier? ReadBarrier { get; set; }

    /// <summary>
    /// Like <see cref="ReadBarrier"/>, but only for the first read: once every participant has read the clock it is
    /// cleared, so a command that runs again after losing the race is not held.
    /// </summary>
    public Barrier? FirstReadBarrier { get; set; }

    /// <summary>When set, replaces the machine's time zone as the local one.</summary>
    public TimeZoneInfo? LocalZone { get; set; }

    public override TimeZoneInfo LocalTimeZone => LocalZone ?? base.LocalTimeZone;

    public override DateTimeOffset GetUtcNow()
    {
        WaitFor(ReadBarrier);
        if (FirstReadBarrier is { } first)
        {
            WaitFor(first);
            FirstReadBarrier = null;
        }

        return base.GetUtcNow() + _offset;
    }

    /// <remarks>
    /// The wait is long because a busy CI runner, running test collections side by side, can take more than 10 seconds
    /// to bring the other command to the clock; a race that never meets still fails, only later.
    /// </remarks>
    private static void WaitFor(Barrier? barrier)
    {
        if (barrier is not null && !barrier.SignalAndWait(TimeSpan.FromSeconds(60)))
        {
            throw new TimeoutException("Not every participant read the clock.");
        }
    }

    public void Advance(TimeSpan amount) => _offset += amount;

    /// <summary>Moves the clock so the local wall-clock time is <paramref name="localNow"/>.</summary>
    public void SetLocalNow(DateTime localNow)
    {
        var local = DateTime.SpecifyKind(localNow, DateTimeKind.Unspecified);
        _offset = new DateTimeOffset(local, LocalTimeZone.GetUtcOffset(local)) - base.GetUtcNow();
    }

    public void Reset()
    {
        _offset = TimeSpan.Zero;
        LocalZone = null;
        ReadBarrier = null;
        FirstReadBarrier = null;
    }
}
