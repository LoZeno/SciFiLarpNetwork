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
        var retryAfter = context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var remaining) ? remaining : window;
        await RecordAsync(httpContext, window, retryAfter, attempts, key, source, cancellationToken);
        httpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        httpContext.Response.ContentType = SirenMediaTypes.Json;
        var response = httpContext.RequestServices.GetRequiredService<IApiErrorResponseFactory>().Create(
            httpContext,
            StatusCodes.Status429TooManyRequests,
            errorCode,
            errorCode);
        await SirenJson.SerializeAsync(httpContext.Response.Body, response, cancellationToken);
    }

    /// <summary>
    /// Logs a refusal and sets its <c>Retry-After</c> header, for a limit that writes its own answer because it counts
    /// something only the application knows, such as wrong codes.
    /// </summary>
    public static async ValueTask RecordAsync(
        HttpContext httpContext,
        TimeSpan window,
        TimeSpan retryAfter,
        string attempts,
        string key,
        Func<CancellationToken, Task<string>> source,
        CancellationToken cancellationToken)
    {
        await httpContext.RequestServices.GetRequiredService<RateLimitRejectionLog>().RecordAsync(
            attempts,
            key,
            source,
            httpContext.Request.PathBase + httpContext.Request.Path,
            window,
            cancellationToken);
        httpContext.Response.Headers.RetryAfter =
            Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
    }
}
