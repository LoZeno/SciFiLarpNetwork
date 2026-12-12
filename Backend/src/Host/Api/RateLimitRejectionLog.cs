using System.Collections.Concurrent;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>
/// Writes one warning per kind of attempt, limit key and window when rate-limited attempts are refused, so
/// operators can spot a device guessing passwords or codes without a flood of log lines. It never logs what was sent.
/// </summary>
internal sealed partial class RateLimitRejectionLog(ILogger<RateLimitRejectionLog> logger, TimeProvider timeProvider)
{
    private readonly ConcurrentDictionary<(string Attempts, string Key), DateTimeOffset> nextWarningAt = new();
    private long nextSweepAtTicks;

    /// <summary>
    /// Writes the warning when one is due for <paramref name="key"/>. The source is worked out only then, so a flood of
    /// refused attempts costs no more than one lookup per window.
    /// </summary>
    /// <param name="attempts">What was attempted, in words for the log, such as <c>administrator sign-in</c>.</param>
    /// <param name="key">What the limit counts by, such as a client address or a hashed device cookie.</param>
    /// <param name="source">Who made the attempts: a client address, or a device and its address.</param>
    public async ValueTask RecordAsync(
        string attempts,
        string key,
        Func<CancellationToken, Task<string>> source,
        string path,
        TimeSpan window,
        CancellationToken cancellationToken)
    {
        if (IsDue(attempts, key, window))
        {
            LogRefused(attempts, await source(cancellationToken), path, (int)window.TotalSeconds);
        }
    }

    private bool IsDue(string attempts, string key, TimeSpan window)
    {
        var now = timeProvider.GetUtcNow();
        SweepExpired(now, window);
        var entry = (attempts, key);
        var due = nextWarningAt.GetOrAdd(entry, DateTimeOffset.MinValue);
        return now >= due && nextWarningAt.TryUpdate(entry, now + window, due);
    }

    /// <summary>
    /// At most once a window, forgets keys whose warning is due again; a forgotten key behaves exactly like one never
    /// seen. Keys can come from the client (any device cookie is hashed before the device check runs), so without this
    /// the map would grow for as long as the server runs.
    /// </summary>
    private void SweepExpired(DateTimeOffset now, TimeSpan window)
    {
        var due = Interlocked.Read(ref nextSweepAtTicks);
        if (now.UtcTicks < due || Interlocked.CompareExchange(ref nextSweepAtTicks, (now + window).UtcTicks, due) != due)
        {
            return;
        }

        foreach (var expired in nextWarningAt.Where(item => item.Value <= now))
        {
            // Removes the entry only if no warning was claimed for it meanwhile.
            nextWarningAt.TryRemove(expired);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Too many {Attempts} attempts from {Source} on {Path}; refusing them for up to {WindowSeconds} seconds.")]
    private partial void LogRefused(string attempts, string source, string path, int windowSeconds);
}
