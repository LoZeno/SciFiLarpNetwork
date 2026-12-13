using System.Threading.RateLimiting;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>
/// Reads a rate limit's <c>PermitLimit</c> and <c>WindowSeconds</c> each time they are needed, so a changed setting
/// applies to limits that start after the change. The defaults allow 10 attempts a minute.
/// </summary>
internal sealed class RateLimitSettings(IConfigurationSection section)
{
    private const int DefaultPermitLimit = 10;
    private const int DefaultWindowSeconds = 60;

    public TimeSpan Window => TimeSpan.FromSeconds(section.GetValue("WindowSeconds", DefaultWindowSeconds));

    public FixedWindowRateLimiterOptions FixedWindow() => new()
    {
        PermitLimit = section.GetValue("PermitLimit", DefaultPermitLimit),
        Window = Window,
        QueueLimit = 0
    };
}
