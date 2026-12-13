using System.Threading.RateLimiting;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>
/// One rate limit, bound from a <c>RateLimit</c> section and named after it. The defaults allow 10 attempts a minute. A
/// value that is not a positive whole number stops start-up; a changed setting applies to limits that start after the
/// change.
/// </summary>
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

    internal static void Register(IServiceCollection services, IConfiguration configuration, string section) =>
        services.AddOptions<RateLimitOptions>(section)
            .Bind(configuration.GetSection(section))
            .Validate(
                options => options is { PermitLimit: > 0, WindowSeconds: > 0 },
                $"{section}:PermitLimit and {section}:WindowSeconds must be positive whole numbers.")
            .ValidateOnStart();
}
