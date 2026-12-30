using SciFiLarpNetwork.Backend.Application.Breaches;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>The stable Siren error codes of a hacking session. Each code is also its localization key.</summary>
public static class BreachErrors
{
    public const string BreachEnded = "errors.breachEnded";
    public const string NetworkNotBreached = "errors.networkNotBreached";
    public const string NodeProtected = "errors.nodeProtected";
    public const string NodeNotOpen = "errors.nodeNotOpen";
    public const string FileGone = "errors.breachFileGone";
    public const string FileLocked = "errors.breachFileLocked";

    /// <summary>There is no hacking session on the device, or no longer; the hacker must identify again.</summary>
    public static ApiException Ended() => Create(StatusCodes.Status401Unauthorized, BreachEnded);

    public static ApiException NotBreached() => Create(StatusCodes.Status403Forbidden, NetworkNotBreached);

    public static ApiException ToApiException(BreachNodeRefusal refusal) =>
        refusal switch
        {
            BreachNodeRefusal.NotFound => Create(StatusCodes.Status404NotFound, ApiErrorCodes.NotFound),
            BreachNodeRefusal.Protected => Create(StatusCodes.Status403Forbidden, NodeProtected),
            BreachNodeRefusal.NotOpen => Create(StatusCodes.Status403Forbidden, NodeNotOpen),
            BreachNodeRefusal.BreachEnded => Ended(),
            BreachNodeRefusal.FileNotFound => Create(StatusCodes.Status404NotFound, FileGone),
            BreachNodeRefusal.FileLocked => Create(StatusCodes.Status403Forbidden, FileLocked),
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "There is no error for this refusal.")
        };

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
