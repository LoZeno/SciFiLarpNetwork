using System.Globalization;
using System.Threading.RateLimiting;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>One rate limit, read from a <c>RateLimit</c> section at start-up. The defaults allow 10 attempts a minute.</summary>
public sealed class RateLimitOptions
{
    internal const int DefaultPermitLimit = 10;

    public int PermitLimit { get; set; } = DefaultPermitLimit;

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
    /// server. Surrounding spaces and a leading plus sign are allowed, as the configuration binder allowed them.
    /// </summary>
    internal static RateLimitOptions Read(IConfiguration configuration, string section, int defaultPermitLimit)
    {
        var options = new RateLimitOptions();
        options.PermitLimit = ReadPositive(configuration, $"{section}:{nameof(PermitLimit)}", defaultPermitLimit);
        options.WindowSeconds = ReadPositive(configuration, $"{section}:{nameof(WindowSeconds)}", options.WindowSeconds);
        return options;
    }

    private static int ReadPositive(IConfiguration configuration, string key, int defaultValue) =>
        configuration[key] is not { } text ? defaultValue
        : int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value > 0 ? value
        : throw new InvalidOperationException($"The setting {key} must be a positive whole number; it is '{text}'.");
}
