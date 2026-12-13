using System.Globalization;
using System.Threading.RateLimiting;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>One rate limit, read from a <c>RateLimit</c> section at start-up. The defaults allow 10 attempts a minute.</summary>
public sealed class RateLimitOptions
{
    public int PermitLimit { get; set; } = 10;

    public int WindowSeconds { get; set; } = 60;

    internal TimeSpan Window => TimeSpan.FromSeconds(WindowSeconds);

    internal FixedWindowRateLimiterOptions FixedWindow() => new()
    {
        PermitLimit = PermitLimit,
        Window = Window,
        QueueLimit = 0
    };

    /// <summary>
    /// Reads the section; a missing value takes its default, and one that is not a positive whole number stops the
    /// server.
    /// </summary>
    internal static RateLimitOptions Read(IConfiguration configuration, string section)
    {
        var options = new RateLimitOptions();
        if (ReadPositive(configuration, section, nameof(PermitLimit), options.PermitLimit) is not { } permitLimit ||
            ReadPositive(configuration, section, nameof(WindowSeconds), options.WindowSeconds) is not { } windowSeconds)
        {
            throw new InvalidOperationException(
                $"{section}:PermitLimit and {section}:WindowSeconds must be positive whole numbers.");
        }

        options.PermitLimit = permitLimit;
        options.WindowSeconds = windowSeconds;
        return options;
    }

    private static int? ReadPositive(IConfiguration configuration, string section, string key, int defaultValue) =>
        configuration[$"{section}:{key}"] is not { } text ? defaultValue
        : int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0 ? value
        : null;
}
