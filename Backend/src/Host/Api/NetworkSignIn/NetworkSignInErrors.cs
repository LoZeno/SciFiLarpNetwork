using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>Maps sign-in refusals and session errors to stable Siren error codes. Each code is also its localization key.</summary>
public static class NetworkSignInErrors
{
    public const string NotRecognised = "errors.signInNotRecognised";
    public const string NotActive = "errors.signInNotActive";
    public const string NotRegisteredToday = "errors.signInNotRegisteredToday";
    public const string NetworkNotAllowed = "errors.signInNetworkNotAllowed";
    public const string SessionEnded = "errors.characterSessionEnded";
    public const string TooManySignInAttempts = AdministratorErrors.TooManySignInAttempts;

    public static ApiException ToApiException(SignInRefusal refusal) =>
        refusal switch
        {
            SignInRefusal.NotRecognised => Create(StatusCodes.Status401Unauthorized, NotRecognised),
            SignInRefusal.NotActive => Create(StatusCodes.Status403Forbidden, NotActive),
            SignInRefusal.NotRegisteredToday => Create(StatusCodes.Status403Forbidden, NotRegisteredToday),
            SignInRefusal.NetworkNotAllowed => Create(StatusCodes.Status403Forbidden, NetworkNotAllowed),
            _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "Unknown sign-in refusal.")
        };

    public static ApiException Ended() => Create(StatusCodes.Status401Unauthorized, SessionEnded);

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
