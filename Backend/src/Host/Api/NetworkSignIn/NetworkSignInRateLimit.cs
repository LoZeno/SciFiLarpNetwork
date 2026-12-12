using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>
/// Limits network sign-in attempts per client address, so access codes cannot be guessed without end. The limit is
/// read from <c>NetworkSignIn:RateLimit:PermitLimit</c> and <c>WindowSeconds</c>; the defaults allow 10 attempts a
/// minute.
/// </summary>
public sealed class NetworkSignInRateLimit : IRateLimiterPolicy<string>
{
    public const string PolicyName = "network-sign-in";
    private const int DefaultPermitLimit = 10;
    private const int DefaultWindowSeconds = 60;

    private readonly int permitLimit;
    private readonly TimeSpan window;

    public NetworkSignInRateLimit(IConfiguration configuration)
    {
        var section = configuration.GetSection("NetworkSignIn:RateLimit");
        permitLimit = section.GetValue("PermitLimit", DefaultPermitLimit);
        window = TimeSpan.FromSeconds(section.GetValue("WindowSeconds", DefaultWindowSeconds));
        OnRejected = (context, cancellationToken) => RateLimitRejections.WriteAsync(
            context, window, "network sign-in", NetworkSignInErrors.TooManySignInAttempts, cancellationToken);
    }

    public Func<OnRejectedContext, CancellationToken, ValueTask> OnRejected { get; }

    public RateLimitPartition<string> GetPartition(HttpContext httpContext) =>
        RateLimitPartition.GetFixedWindowLimiter(
            RateLimitRejections.ClientAddress(httpContext),
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = window, QueueLimit = 0 });
}
