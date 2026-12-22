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

    /// <summary>
    /// Runs <paramref name="commands"/> so they overlap: each waits at its first clock read until all have read it.
    /// Each starts on its own thread, because a command that reaches the clock before its first real await would
    /// otherwise hold the starting thread at the barrier, and the next command would never start.
    /// </summary>
    public Task<T[]> RaceAsync<T>(params Func<Task<T>>[] commands)
    {
        FirstReadBarrier = new Barrier(commands.Length);
        return Task.WhenAll(commands.Select(Task.Run));
    }

    /// <inheritdoc cref="RaceAsync{T}"/>
    public async Task<(T1 First, T2 Second)> RaceBothAsync<T1, T2>(Func<Task<T1>> first, Func<Task<T2>> second)
    {
        FirstReadBarrier = new Barrier(2);
        var firstRun = Task.Run(first);
        var secondRun = Task.Run(second);
        await Task.WhenAll(firstRun, secondRun);
        return (await firstRun, await secondRun);
    }

    /// <summary>
    /// Starts <paramref name="command"/> and returns once it waits at its first clock read, holding whatever locks it
    /// took before; <see cref="ReleaseHeldReader"/> lets it go on. A command started meanwhile that reads the clock
    /// itself releases it instead.
    /// </summary>
    public async Task<Task<T>> HoldAtFirstReadAsync<T>(Func<Task<T>> command, CancellationToken cancellationToken)
    {
        var barrier = new Barrier(2);
        FirstReadBarrier = barrier;
        var run = Task.Run(command, cancellationToken);
        var giveUp = DateTime.UtcNow.AddSeconds(30);
        while (barrier.ParticipantsRemaining != 1)
        {
            if (DateTime.UtcNow > giveUp)
            {
                throw new TimeoutException("The held command never read the clock.");
            }

            await Task.Delay(20, cancellationToken);
        }

        return run;
    }

    public void ReleaseHeldReader() => GetUtcNow();

    /// <summary>Whether <paramref name="command"/> is still running a second after this is called.</summary>
    public static async Task<bool> IsWaitingAsync(Task command, CancellationToken cancellationToken) =>
        await Task.WhenAny(command, Task.Delay(TimeSpan.FromSeconds(1), cancellationToken)) != command;

    public override DateTimeOffset GetUtcNow()
    {
        WaitFor(ReadBarrier);
        if (FirstReadBarrier is { } first)
        {
            try
            {
                WaitFor(first);
            }
            finally
            {
                // Cleared on a timeout too, so the other side does not wait its own full minute before the test fails.
                FirstReadBarrier = null;
            }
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
