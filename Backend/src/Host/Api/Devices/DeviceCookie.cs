namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <summary>
/// The cookie that carries a registered device's secret. Page scripts cannot read it, it is sent only to the API of
/// this site, and every response that confirms the device renews it, because browsers cap cookie lifetimes at about
/// 400 days.
/// </summary>
public static class DeviceCookie
{
    public const string Name = "device";

    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(400);

    public static string? Read(HttpRequest request) =>
        request.Cookies.TryGetValue(Name, out var secret) ? secret : null;

    public static bool IsPresent(HttpRequest request) => request.Cookies.ContainsKey(Name);

    public static void Write(HttpContext context, string secret) =>
        context.Response.Cookies.Append(Name, secret, Options(context, Lifetime));

    public static void Renew(HttpContext context)
    {
        if (Read(context.Request) is { } secret)
        {
            Write(context, secret);
        }
    }

    public static void Clear(HttpContext context)
    {
        if (IsPresent(context.Request))
        {
            context.Response.Cookies.Delete(Name, Options(context, TimeSpan.Zero));
        }
    }

    private static CookieOptions Options(HttpContext context, TimeSpan maxAge) =>
        new()
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            IsEssential = true,
            Path = $"{context.Request.PathBase}/api",
            MaxAge = maxAge
        };
}
