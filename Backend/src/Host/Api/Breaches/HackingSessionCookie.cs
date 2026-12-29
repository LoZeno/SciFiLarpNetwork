using SciFiLarpNetwork.Backend.Api.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>
/// The <see cref="SessionCookie"/> of a hacking session. It is not the character session's cookie, so no player route can
/// take one for the other.
/// </summary>
public static class HackingSessionCookie
{
    public const string Name = "hacking-session";

    private static readonly SessionCookie Cookie = new(Name);

    public static string? Read(HttpRequest request) => Cookie.Read(request);

    public static void Write(HttpContext context, string token, DateTimeOffset expiresAtUtc) =>
        Cookie.Write(context, token, expiresAtUtc);

    public static void Clear(HttpContext context) => Cookie.Clear(context);
}
