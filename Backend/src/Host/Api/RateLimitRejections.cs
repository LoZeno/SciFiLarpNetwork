using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using SciFiLarpNetwork.Backend.Api.ErrorResponses;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>Answers a rate-limited request with 429, a <c>Retry-After</c> header and a stable Siren error, and logs it.</summary>
internal static class RateLimitRejections
{
    /// <summary>Partitions requests by client address.</summary>
    public static string ClientAddress(HttpContext context) =>
        context.Connection.RemoteIpAddress?.ToString() ?? string.Empty;

    public static ValueTask WriteAsync(
        OnRejectedContext context,
        TimeSpan window,
        string attempts,
        string errorCode,
        CancellationToken cancellationToken) =>
        WriteAsync(context, window, attempts, errorCode, ClientAddress(context.HttpContext), cancellationToken);

    /// <param name="source">Who made the attempts, for the log: the same thing the limit counts by.</param>
    public static async ValueTask WriteAsync(
        OnRejectedContext context,
        TimeSpan window,
        string attempts,
        string errorCode,
        string source,
        CancellationToken cancellationToken)
    {
        var httpContext = context.HttpContext;
        httpContext.RequestServices.GetRequiredService<RateLimitRejectionLog>().Record(
            attempts,
            source,
            httpContext.Request.PathBase + httpContext.Request.Path,
            window);
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var remaining) ? remaining : window;
        httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        httpContext.Response.Headers.RetryAfter =
            Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        httpContext.Response.ContentType = SirenMediaTypes.Json;
        var response = httpContext.RequestServices.GetRequiredService<IApiErrorResponseFactory>().Create(
            httpContext,
            StatusCodes.Status429TooManyRequests,
            errorCode,
            errorCode);
        await SirenJson.SerializeAsync(httpContext.Response.Body, response, cancellationToken);
    }
}
