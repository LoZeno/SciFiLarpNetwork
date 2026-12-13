using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>
/// Limits administrator sign-in attempts per client address, so guesses from one device cannot go on without end. The
/// limit is read from <c>AdministratorSignIn:RateLimit</c> (see <see cref="RateLimitOptions"/>). The same rate limiter
/// also carries the policies of <see cref="DeviceRegistrationRateLimit"/> and <see cref="NetworkSignInRateLimit"/>.
/// </summary>
public static class AdministratorSignInRateLimit
{
    public const string PolicyName = "administrator-sign-in";
    internal const string SettingsSection = "AdministratorSignIn:RateLimit";

    extension(IServiceCollection services)
    {
        public IServiceCollection AddAdministratorSignInRateLimit(IConfiguration configuration)
        {
            RateLimitOptions.Register(services, configuration, SettingsSection);
            RateLimitOptions.Register(services, configuration, DeviceRegistrationRateLimit.SettingsSection);
            RateLimitOptions.Register(services, configuration, NetworkSignInRateLimit.SettingsSection);

            services.AddSingleton<RateLimitRejectionLog>();
            return services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.AddPolicy(PolicyName, context => RateLimitPartition.GetFixedWindowLimiter(
                    RateLimitRejections.ClientAddress(context), _ => Settings(context).FixedWindow()));
                options.OnRejected = (context, cancellationToken) => RateLimitRejections.WriteAsync(
                    context, Settings(context.HttpContext).Window, "administrator sign-in",
                    AdministratorErrors.TooManySignInAttempts, cancellationToken);
                options.AddPolicy<string, DeviceRegistrationRateLimit>(DeviceRegistrationRateLimit.PolicyName);
                options.AddPolicy<string, NetworkSignInRateLimit>(NetworkSignInRateLimit.PolicyName);
            });
        }
    }

    private static RateLimitOptions Settings(HttpContext context) =>
        context.RequestServices.GetRequiredService<IOptionsMonitor<RateLimitOptions>>().Get(SettingsSection);
}
