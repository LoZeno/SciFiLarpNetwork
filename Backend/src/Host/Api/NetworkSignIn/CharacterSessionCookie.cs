namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>The <see cref="SessionCookie"/> of a character session.</summary>
public static class CharacterSessionCookie
{
    public const string Name = "character-session";

    private static readonly SessionCookie Cookie = new(Name);

    public static string? Read(HttpRequest request) => Cookie.Read(request);

    public static void Write(HttpContext context, string token, DateTimeOffset expiresAtUtc) =>
        Cookie.Write(context, token, expiresAtUtc);

    public static void Clear(HttpContext context) => Cookie.Clear(context);
}
