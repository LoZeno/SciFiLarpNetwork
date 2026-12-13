using System.Security.Cryptography;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Application.Devices;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>
/// Limits network sign-in attempts per device, so access codes cannot be guessed without end, while terminals behind
/// one venue address do not share a limit. A request without a device cookie is counted by client address. The limit
/// is read from <c>NetworkSignIn:RateLimit</c> (see <see cref="RateLimitOptions"/>).
/// </summary>
public sealed class NetworkSignInRateLimit : IRateLimiterPolicy<string>
{
    public const string PolicyName = "network-sign-in";
    internal const string SettingsSection = "NetworkSignIn:RateLimit";

    private readonly IOptionsMonitor<RateLimitOptions> settings;

    public NetworkSignInRateLimit(IOptionsMonitor<RateLimitOptions> settings)
    {
        this.settings = settings;
        OnRejected = (context, cancellationToken) => RateLimitRejections.WriteAsync(
            context, Settings.Window, "network sign-in", NetworkSignInErrors.TooManySignInAttempts,
            PartitionKey(context.HttpContext), token => SourceAsync(context.HttpContext, token), cancellationToken);
    }

    public Func<OnRejectedContext, CancellationToken, ValueTask> OnRejected { get; }

    private RateLimitOptions Settings => settings.Get(SettingsSection);

    public RateLimitPartition<string> GetPartition(HttpContext httpContext) =>
        RateLimitPartition.GetFixedWindowLimiter(PartitionKey(httpContext), _ => Settings.FixedWindow());

    /// <summary>Names the registered device in the warning, so an operator behind one venue address can tell which
    /// terminal is guessing codes.</summary>
    private static async Task<string> SourceAsync(HttpContext httpContext, CancellationToken cancellationToken)
    {
        var address = RateLimitRejections.ClientAddress(httpContext);
        var device = await httpContext.RequestServices.GetRequiredService<IDeviceAccessService>()
            .FindDeviceAsync(DeviceCookie.Read(httpContext.Request), cancellationToken);
        return device is null ? address : $"device \"{device.Name}\" at {address}";
    }

    /// <summary>The device secret is hashed, so the limiter never holds it.</summary>
    private static string PartitionKey(HttpContext httpContext) =>
        DeviceCookie.Read(httpContext.Request) is { Length: > 0 } secret
            ? $"device:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret)))}"
            : $"address:{RateLimitRejections.ClientAddress(httpContext)}";
}
