using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>
/// Limits administrator sign-in attempts per client address, so guesses from one device cannot go on without end. The
/// limit is read from <c>AdministratorSignIn:RateLimit:PermitLimit</c> and <c>WindowSeconds</c>; the defaults allow 10
/// attempts a minute; a changed setting applies to addresses whose limit starts after the change. The same rate limiter
/// also carries the policies of <see cref="DeviceRegistrationRateLimit"/> and <see cref="NetworkSignInRateLimit"/>.
/// </summary>
public static class AdministratorSignInRateLimit
{
    public const string PolicyName = "administrator-sign-in";

    extension(IServiceCollection services)
    {
        public IServiceCollection AddAdministratorSignInRateLimit(IConfiguration configuration)
        {
            var settings = new RateLimitSettings(configuration.GetSection("AdministratorSignIn:RateLimit"));

            services.AddSingleton<RateLimitRejectionLog>();
            return services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.AddPolicy(PolicyName, context => RateLimitPartition.GetFixedWindowLimiter(
                    RateLimitRejections.ClientAddress(context), _ => settings.FixedWindow()));
                options.OnRejected = (context, cancellationToken) => RateLimitRejections.WriteAsync(
                    context, settings.Window, "administrator sign-in", AdministratorErrors.TooManySignInAttempts, cancellationToken);
                options.AddPolicy<string, DeviceRegistrationRateLimit>(DeviceRegistrationRateLimit.PolicyName);
                options.AddPolicy<string, NetworkSignInRateLimit>(NetworkSignInRateLimit.PolicyName);
            });
        }
    }
}
