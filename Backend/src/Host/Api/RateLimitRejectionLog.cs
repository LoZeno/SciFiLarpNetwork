using System.Collections.Concurrent;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>
/// Writes one warning per kind of attempt, limit key and window when rate-limited attempts are refused, so
/// operators can spot a device guessing passwords or codes without a flood of log lines. It never logs what was sent.
/// </summary>
internal sealed partial class RateLimitRejectionLog(ILogger<RateLimitRejectionLog> logger, TimeProvider timeProvider)
{
    private readonly ConcurrentDictionary<(string Attempts, string Key), DateTimeOffset> nextWarningAt = new();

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
        var entry = (attempts, key);
        var due = nextWarningAt.GetOrAdd(entry, DateTimeOffset.MinValue);
        return now >= due && nextWarningAt.TryUpdate(entry, now + window, due);
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Too many {Attempts} attempts from {Source} on {Path}; refusing them for up to {WindowSeconds} seconds.")]
    private partial void LogRefused(string attempts, string source, string path, int windowSeconds);
}
