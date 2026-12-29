namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>The stable Siren error codes of a hacking session. Each code is also its localization key.</summary>
public static class BreachErrors
{
    public const string BreachEnded = "errors.breachEnded";
    public const string NetworkNotBreached = "errors.networkNotBreached";

    /// <summary>There is no hacking session on the device, or no longer; the hacker must identify again.</summary>
    public static ApiException Ended() => Create(StatusCodes.Status401Unauthorized, BreachEnded);

    public static ApiException NotBreached() => Create(StatusCodes.Status403Forbidden, NetworkNotBreached);

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
