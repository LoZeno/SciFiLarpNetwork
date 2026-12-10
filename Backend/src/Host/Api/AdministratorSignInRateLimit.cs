using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using SciFiLarpNetwork.Backend.Api.ErrorResponses;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>
/// Limits administrator sign-in attempts per client address. Device registration opens sign-in to every browser on
/// the venue network, so guesses from one device must not go on without end. The limit is read from
/// <c>AdministratorSignIn:RateLimit:PermitLimit</c> and <c>WindowSeconds</c>; the defaults allow 10 attempts a minute.
/// </summary>
public static class AdministratorSignInRateLimit
{
    public const string PolicyName = "administrator-sign-in";
    private const int DefaultPermitLimit = 10;
    private const int DefaultWindowSeconds = 60;

    extension(IServiceCollection services)
    {
        public IServiceCollection AddAdministratorSignInRateLimit(IConfiguration configuration)
        {
            var section = configuration.GetSection("AdministratorSignIn:RateLimit");
            var permitLimit = section.GetValue("PermitLimit", DefaultPermitLimit);
            var window = TimeSpan.FromSeconds(section.GetValue("WindowSeconds", DefaultWindowSeconds));

            services.AddSingleton<AdministratorSignInRejectionLog>();
            return services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
                options.AddPolicy(PolicyName, context => RateLimitPartition.GetFixedWindowLimiter(
                    context.Connection.RemoteIpAddress?.ToString() ?? string.Empty,
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = permitLimit, Window = window, QueueLimit = 0 }));
                options.OnRejected = (context, cancellationToken) => WriteRejectionAsync(context, window, cancellationToken);
            });
        }
    }

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, TimeSpan window, CancellationToken cancellationToken)
    {
        var httpContext = context.HttpContext;
        httpContext.RequestServices.GetRequiredService<AdministratorSignInRejectionLog>().Record(
            httpContext.Connection.RemoteIpAddress?.ToString() ?? string.Empty,
            httpContext.Request.PathBase + httpContext.Request.Path,
            window);
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var remaining) ? remaining : window;
        httpContext.Response.Headers.RetryAfter =
            Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        httpContext.Response.ContentType = SirenMediaTypes.Json;
        var response = httpContext.RequestServices.GetRequiredService<IApiErrorResponseFactory>().Create(
            httpContext,
            StatusCodes.Status429TooManyRequests,
            AdministratorErrors.TooManySignInAttempts,
            AdministratorErrors.TooManySignInAttempts);
        await SirenJson.SerializeAsync(httpContext.Response.Body, response, cancellationToken);
    }
}
