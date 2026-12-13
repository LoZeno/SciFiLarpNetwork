using System.Collections.Concurrent;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>
/// The rate limits in force, by settings section. Start-up refuses invalid values. A value changed while the server
/// runs applies to limits that start after the change; a changed value that is not valid is logged once and ignored,
/// so the previous limit stays in force instead of every new limit failing.
/// </summary>
public sealed partial class RateLimits(IConfiguration configuration, ILogger<RateLimits> logger)
{
    private readonly ConcurrentDictionary<string, RateLimitOptions> lastValid = new();
    private readonly ConcurrentDictionary<string, string> lastRefusal = new();

    /// <summary>The section's current limit, or its last valid one when the current values are not valid.</summary>
    public RateLimitOptions For(string section)
    {
        if (RateLimitOptions.TryRead(configuration, section, out var refusal) is { } current)
        {
            lastValid[section] = current;
            lastRefusal.TryRemove(section, out _);
            return current;
        }

        if (!lastRefusal.TryGetValue(section, out var known) || known != refusal)
        {
            lastRefusal[section] = refusal!;
            LogChangeIgnored(section, refusal!);
        }

        return lastValid.GetValueOrDefault(section) ?? new RateLimitOptions();
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Ignoring the changed {Section} settings, which are not valid: {Reason} The previous limit stays in force.")]
    private partial void LogChangeIgnored(string section, string reason);
}
