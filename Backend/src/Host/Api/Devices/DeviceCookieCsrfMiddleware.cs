namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>
/// Refuses state-changing requests that carry the device cookie but come from another site. <c>SameSite=Strict</c>
/// already keeps browsers from sending the cookie cross-site; this check covers browsers and same-site origins that
/// would. It trusts the browser's <c>Sec-Fetch-Site</c> header and, when that is missing, compares the <c>Origin</c>
/// host with the request host. The scheme is not compared, because a TLS-terminating proxy changes it.
/// </summary>
public sealed class DeviceCookieCsrfMiddleware(RequestDelegate next)
{
    public Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;
        if (!HttpMethods.IsGet(request.Method) &&
            !HttpMethods.IsHead(request.Method) &&
            !HttpMethods.IsOptions(request.Method) &&
            !HttpMethods.IsTrace(request.Method) &&
            DeviceCookie.IsPresent(request) &&
            !IsSameOrigin(request))
        {
            throw new ApiException(StatusCodes.Status403Forbidden, ApiErrorCodes.Forbidden, ApiErrorCodes.Forbidden);
        }

        return next(context);
    }

    private static bool IsSameOrigin(HttpRequest request)
    {
        var fetchSite = request.Headers["Sec-Fetch-Site"].ToString();
        if (fetchSite.Length > 0)
        {
            return string.Equals(fetchSite, "same-origin", StringComparison.OrdinalIgnoreCase);
        }

        var origin = request.Headers.Origin.ToString();
        return origin.Length == 0 ||
               (Uri.TryCreate(origin, UriKind.Absolute, out var originUri) &&
                string.Equals(originUri.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase));
    }
}
