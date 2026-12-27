using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using SciFiLarpNetwork.Backend.Api.Devices;

namespace SciFiLarpNetwork.Backend.Api.HackingChallenges;

/// <summary>
/// Bounds the requests one device sends to its challenges. It is far above the keystroke cap, which decides what counts in
/// the game: a player at the highest cap who sends every key alone stays below it. The limit is read from
/// <c>HackingChallenge:RateLimit</c> (see <see cref="RateLimits"/>).
/// </summary>
public sealed class HackingChallengeRateLimit(RateLimits limits) : IRateLimiterPolicy<string>
{
    public const string PolicyName = "hacking-challenge";
    internal const string SettingsSection = "HackingChallenge:RateLimit";

    /// <summary>The highest cap is 20 keys a second, so 1200 a minute.</summary>
    internal const int DefaultPermitLimit = 1500;

    private readonly RateLimitOptions settings = limits.For(SettingsSection);

    public Func<OnRejectedContext, CancellationToken, ValueTask> OnRejected =>
        (context, cancellationToken) => RateLimitRejections.WriteAsync(
            context, settings.Window, "hacking challenge", HackingChallengeErrors.TooManyChallengeRequests,
            DeviceRateLimitSource.PartitionKey(context.HttpContext),
            token => DeviceRateLimitSource.DescribeAsync(context.HttpContext, token), cancellationToken);

    public RateLimitPartition<string> GetPartition(HttpContext httpContext) =>
        RateLimitPartition.GetFixedWindowLimiter(
            DeviceRateLimitSource.PartitionKey(httpContext), _ => settings.FixedWindow());
}
