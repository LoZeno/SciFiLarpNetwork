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
        WriteAsync(context, window, attempts, errorCode, ClientAddress(context.HttpContext),
            (_) => Task.FromResult(ClientAddress(context.HttpContext)), cancellationToken);

    /// <param name="key">What the limit counts by; the warning is de-duplicated by it.</param>
    /// <param name="source">Who made the attempts, for the log; called only when a warning is due.</param>
    public static async ValueTask WriteAsync(
        OnRejectedContext context,
        TimeSpan window,
        string attempts,
        string errorCode,
        string key,
        Func<CancellationToken, Task<string>> source,
        CancellationToken cancellationToken)
    {
        var httpContext = context.HttpContext;
        await httpContext.RequestServices.GetRequiredService<RateLimitRejectionLog>().RecordAsync(
            attempts,
            key,
            source,
            httpContext.Request.PathBase + httpContext.Request.Path,
            window,
            cancellationToken);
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
