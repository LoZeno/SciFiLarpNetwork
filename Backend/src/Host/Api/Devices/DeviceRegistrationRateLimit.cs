using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>
/// Limits device registration attempts per client address, so registration codes cannot be guessed without end. The
/// limit is read from <c>DeviceRegistration:RateLimit</c> (see <see cref="RateLimitOptions"/>).
/// </summary>
public sealed class DeviceRegistrationRateLimit : IRateLimiterPolicy<string>
{
    public const string PolicyName = "device-registration";
    internal const string SettingsSection = "DeviceRegistration:RateLimit";

    private readonly IOptionsMonitor<RateLimitOptions> settings;

    public DeviceRegistrationRateLimit(IOptionsMonitor<RateLimitOptions> settings)
    {
        this.settings = settings;
        OnRejected = (context, cancellationToken) => RateLimitRejections.WriteAsync(
            context, Settings.Window, "device registration", DeviceErrors.TooManyRegistrationAttempts, cancellationToken);
    }

    public Func<OnRejectedContext, CancellationToken, ValueTask> OnRejected { get; }

    private RateLimitOptions Settings => settings.Get(SettingsSection);

    public RateLimitPartition<string> GetPartition(HttpContext httpContext) =>
        RateLimitPartition.GetFixedWindowLimiter(RateLimitRejections.ClientAddress(httpContext), _ => Settings.FixedWindow());
}
