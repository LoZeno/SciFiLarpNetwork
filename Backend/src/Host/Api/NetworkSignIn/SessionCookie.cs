namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>
/// A cookie that carries the token of a session on a registered device. Page scripts cannot read it, it is sent only to
/// the API of this site, and it expires when the session's game day ends.
/// </summary>
internal sealed class SessionCookie(string name)
{
    public string? Read(HttpRequest request) => request.Cookies.TryGetValue(name, out var token) ? token : null;

    public void Write(HttpContext context, string token, DateTimeOffset expiresAtUtc) =>
        context.Response.Cookies.Append(name, token, Options(context, expiresAtUtc));

    public void Clear(HttpContext context)
    {
        if (context.Request.Cookies.ContainsKey(name))
        {
            context.Response.Cookies.Delete(name, Options(context, DateTimeOffset.UnixEpoch));
        }
    }

    private static CookieOptions Options(HttpContext context, DateTimeOffset expires) =>
        new()
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            IsEssential = true,
            Path = $"{context.Request.PathBase}/api",
            Expires = expires
        };
}
