using System.Globalization;
using System.Threading.RateLimiting;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>One rate limit, read from a <c>RateLimit</c> section. The defaults allow 10 attempts a minute.</summary>
public sealed record RateLimitOptions(int PermitLimit = 10, int WindowSeconds = 60)
{
    internal TimeSpan Window => TimeSpan.FromSeconds(WindowSeconds);

    internal FixedWindowRateLimiterOptions FixedWindow() => new()
    {
        PermitLimit = PermitLimit,
        Window = Window,
        QueueLimit = 0
    };

    /// <summary>Reads the section; a missing value takes its default, and one that is not a positive whole number is refused.</summary>
    internal static RateLimitOptions? TryRead(IConfiguration configuration, string section, out string? refusal)
    {
        var defaults = new RateLimitOptions();
        if (TryReadPositive(configuration, section, nameof(PermitLimit), defaults.PermitLimit) is { } permitLimit &&
            TryReadPositive(configuration, section, nameof(WindowSeconds), defaults.WindowSeconds) is { } windowSeconds)
        {
            refusal = null;
            return new RateLimitOptions(permitLimit, windowSeconds);
        }

        refusal = $"{section}:PermitLimit and {section}:WindowSeconds must be positive whole numbers.";
        return null;
    }

    /// <summary>Reads the section at start-up, so an invalid value stops the server.</summary>
    internal static void Check(IConfiguration configuration, string section)
    {
        if (TryRead(configuration, section, out var refusal) is null)
        {
            throw new InvalidOperationException(refusal);
        }
    }

    private static int? TryReadPositive(IConfiguration configuration, string section, string key, int defaultValue) =>
        configuration[$"{section}:{key}"] is not { } text ? defaultValue
        : int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0 ? value
        : null;
}
