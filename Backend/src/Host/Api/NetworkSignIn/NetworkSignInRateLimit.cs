using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using SciFiLarpNetwork.Backend.Api.Devices;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>
/// Limits network sign-in attempts per device (see <see cref="DeviceRateLimitSource"/>), so access codes cannot be guessed
/// without end. The limit is read from <c>NetworkSignIn:RateLimit</c> (see <see cref="RateLimits"/>).
/// </summary>
public sealed class NetworkSignInRateLimit(RateLimits limits) : IRateLimiterPolicy<string>
{
    public const string PolicyName = "network-sign-in";
    internal const string SettingsSection = "NetworkSignIn:RateLimit";

    private readonly RateLimitOptions settings = limits.For(SettingsSection);

    public Func<OnRejectedContext, CancellationToken, ValueTask> OnRejected =>
        (context, cancellationToken) => RateLimitRejections.WriteAsync(
            context, settings.Window, "network sign-in", NetworkSignInErrors.TooManySignInAttempts,
            DeviceRateLimitSource.PartitionKey(context.HttpContext),
            token => DeviceRateLimitSource.DescribeAsync(context.HttpContext, token), cancellationToken);

    public RateLimitPartition<string> GetPartition(HttpContext httpContext) =>
        RateLimitPartition.GetFixedWindowLimiter(
            DeviceRateLimitSource.PartitionKey(httpContext), _ => settings.FixedWindow());
}
