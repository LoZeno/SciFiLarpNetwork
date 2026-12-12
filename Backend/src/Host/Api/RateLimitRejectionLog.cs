using System.Collections.Concurrent;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>
/// Writes one warning per kind of attempt, source and limit window when rate-limited attempts are refused, so
/// operators can spot a device guessing passwords or codes without a flood of log lines. It never logs what was sent.
/// </summary>
internal sealed partial class RateLimitRejectionLog(ILogger<RateLimitRejectionLog> logger, TimeProvider timeProvider)
{
    private readonly ConcurrentDictionary<(string Attempts, string Source), DateTimeOffset> nextWarningAt = new();

    /// <param name="attempts">What was attempted, in words for the log, such as <c>administrator sign-in</c>.</param>
    /// <param name="source">Who made the attempts: a client address, or a device and its address.</param>
    public void Record(string attempts, string source, string path, TimeSpan window)
    {
        var now = timeProvider.GetUtcNow();
        var key = (attempts, source);
        var due = nextWarningAt.GetOrAdd(key, DateTimeOffset.MinValue);
        if (now < due || !nextWarningAt.TryUpdate(key, now + window, due))
        {
            return;
        }

        LogRefused(attempts, source, path, (int)window.TotalSeconds);
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Too many {Attempts} attempts from {Source} on {Path}; refusing them for up to {WindowSeconds} seconds.")]
    private partial void LogRefused(string attempts, string source, string path, int windowSeconds);
}
