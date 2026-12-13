using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>
/// Limits device registration attempts per client address, so registration codes cannot be guessed without end. The
/// limit is read from <c>DeviceRegistration:RateLimit:PermitLimit</c> and <c>WindowSeconds</c>; the defaults allow 10
/// attempts a minute. A changed setting applies to addresses whose limit starts after the change.
/// </summary>
public sealed class DeviceRegistrationRateLimit : IRateLimiterPolicy<string>
{
    public const string PolicyName = "device-registration";

    private readonly RateLimitSettings settings;

    public DeviceRegistrationRateLimit(IConfiguration configuration)
    {
        settings = new RateLimitSettings(configuration.GetSection("DeviceRegistration:RateLimit"));
        OnRejected = (context, cancellationToken) => RateLimitRejections.WriteAsync(
            context, settings.Window, "device registration", DeviceErrors.TooManyRegistrationAttempts, cancellationToken);
    }

    public Func<OnRejectedContext, CancellationToken, ValueTask> OnRejected { get; }

    public RateLimitPartition<string> GetPartition(HttpContext httpContext) =>
        RateLimitPartition.GetFixedWindowLimiter(RateLimitRejections.ClientAddress(httpContext), _ => settings.FixedWindow());
}
