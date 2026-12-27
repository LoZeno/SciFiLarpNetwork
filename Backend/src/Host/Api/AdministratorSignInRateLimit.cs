using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.HackingChallenges;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>
/// Limits administrator sign-in attempts per client address, so guesses from one device cannot go on without end. The
/// limit is read from <c>AdministratorSignIn:RateLimit</c> (see <see cref="RateLimits"/>). The same rate limiter
/// also carries the policies of <see cref="DeviceRegistrationRateLimit"/>, <see cref="NetworkSignInRateLimit"/> and
/// <see cref="HackingChallengeRateLimit"/>.
/// </summary>
public static class AdministratorSignInRateLimit
{
    public const string PolicyName = "administrator-sign-in";
    internal const string SettingsSection = "AdministratorSignIn:RateLimit";

    extension(IServiceCollection services)
    {
        public IServiceCollection AddAdministratorSignInRateLimit(IConfiguration configuration)
        {
            var limits = RateLimits.Read(configuration, new Dictionary<string, int>
            {
                [SettingsSection] = RateLimitOptions.DefaultPermitLimit,
                [DeviceRegistrationRateLimit.SettingsSection] = RateLimitOptions.DefaultPermitLimit,
                [NetworkSignInRateLimit.SettingsSection] = RateLimitOptions.DefaultPermitLimit,
                [HackingChallengeRateLimit.SettingsSection] = HackingChallengeRateLimit.DefaultPermitLimit
            });
            var settings = limits.For(SettingsSection);

            services.AddSingleton(limits);
            services.AddSingleton<RateLimitRejectionLog>();
            return services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.AddPolicy(PolicyName, context => RateLimitPartition.GetFixedWindowLimiter(
                    RateLimitRejections.ClientAddress(context), _ => settings.FixedWindow()));
                options.OnRejected = (context, cancellationToken) => RateLimitRejections.WriteAsync(
                    context, settings.Window, "administrator sign-in", AdministratorErrors.TooManySignInAttempts,
                    cancellationToken);
                options.AddPolicy<string, DeviceRegistrationRateLimit>(DeviceRegistrationRateLimit.PolicyName);
                options.AddPolicy<string, NetworkSignInRateLimit>(NetworkSignInRateLimit.PolicyName);
                options.AddPolicy<string, HackingChallengeRateLimit>(HackingChallengeRateLimit.PolicyName);
            });
        }
    }
}
