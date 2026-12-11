using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>
/// Limits device registration attempts per client address, so registration codes cannot be guessed without end. The
/// limit is read from <c>DeviceRegistration:RateLimit:PermitLimit</c> and <c>WindowSeconds</c>; the defaults allow 10
/// attempts a minute.
/// </summary>
public sealed class DeviceRegistrationRateLimit : IRateLimiterPolicy<string>
{
    public const string PolicyName = "device-registration";
    private const int DefaultPermitLimit = 10;
    private const int DefaultWindowSeconds = 60;

    private readonly int permitLimit;
    private readonly TimeSpan window;

    public DeviceRegistrationRateLimit(IConfiguration configuration)
    {
        var section = configuration.GetSection("DeviceRegistration:RateLimit");
        permitLimit = section.GetValue("PermitLimit", DefaultPermitLimit);
        window = TimeSpan.FromSeconds(section.GetValue("WindowSeconds", DefaultWindowSeconds));
        OnRejected = (context, cancellationToken) => RateLimitRejections.WriteAsync(
            context, window, "device registration", DeviceErrors.TooManyRegistrationAttempts, cancellationToken);
    }

    public Func<OnRejectedContext, CancellationToken, ValueTask> OnRejected { get; }

    public RateLimitPartition<string> GetPartition(HttpContext httpContext) =>
        RateLimitPartition.GetFixedWindowLimiter(
            RateLimitRejections.ClientAddress(httpContext),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = window, QueueLimit = 0 });
}
