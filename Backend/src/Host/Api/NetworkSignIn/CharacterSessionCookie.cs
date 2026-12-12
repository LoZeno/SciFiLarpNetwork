namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>
/// The cookie that carries a character session's token. Page scripts cannot read it, it is sent only to the API of this
/// site, and it expires when the session's game day ends.
/// </summary>
public static class CharacterSessionCookie
{
    public const string Name = "character-session";

    public static string? Read(HttpRequest request) =>
        request.Cookies.TryGetValue(Name, out var token) ? token : null;

    public static void Write(HttpContext context, string token, DateTimeOffset expiresAtUtc) =>
        context.Response.Cookies.Append(Name, token, Options(context, expiresAtUtc));

    public static void Clear(HttpContext context)
    {
        if (context.Request.Cookies.ContainsKey(Name))
        {
            context.Response.Cookies.Delete(Name, Options(context, DateTimeOffset.UnixEpoch));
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
