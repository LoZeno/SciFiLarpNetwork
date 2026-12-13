using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>
/// Limits device registration attempts per client address, so registration codes cannot be guessed without end. The
/// limit is read from <c>DeviceRegistration:RateLimit</c> (see <see cref="RateLimits"/>).
/// </summary>
public sealed class DeviceRegistrationRateLimit(RateLimits limits) : IRateLimiterPolicy<string>
{
    public const string PolicyName = "device-registration";
    internal const string SettingsSection = "DeviceRegistration:RateLimit";

    private readonly RateLimitOptions settings = limits.For(SettingsSection);

    public Func<OnRejectedContext, CancellationToken, ValueTask> OnRejected =>
        (context, cancellationToken) => RateLimitRejections.WriteAsync(
            context, settings.Window, "device registration", DeviceErrors.TooManyRegistrationAttempts, cancellationToken);

    public RateLimitPartition<string> GetPartition(HttpContext httpContext) =>
        RateLimitPartition.GetFixedWindowLimiter(RateLimitRejections.ClientAddress(httpContext), _ => settings.FixedWindow());
}
