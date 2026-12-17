using SciFiLarpNetwork.Backend.Api.Skills;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>Maps sign-in refusals and session errors to stable Siren error codes. Each code is also its localization key.</summary>
public static class NetworkSignInErrors
{
    public const string NotRecognised = "errors.signInNotRecognised";
    public const string PasswordNotRecognised = "errors.signInPasswordNotRecognised";
    public const string InvalidUserName = "errors.invalidSignInUserName";
    public const string InvalidPassword = "errors.invalidSignInPassword";
    public const string UserNameAlreadyUsed = "errors.signInUserNameAlreadyUsed";
    public const string CredentialsNotSaved = "errors.signInCredentialsNotSaved";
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

    /// <summary>As <see cref="ToApiException(SignInRefusal)"/>, for a sign-in with a username and password.</summary>
    public static ApiException ToPasswordApiException(SignInRefusal refusal) =>
        refusal == SignInRefusal.NotRecognised
            ? Create(StatusCodes.Status401Unauthorized, PasswordNotRecognised)
            : ToApiException(refusal);

    public static ApiException ToApiException(SignInCredentialsOutcome outcome) =>
        outcome switch
        {
            SignInCredentialsOutcome.InvalidUserName => Create(StatusCodes.Status400BadRequest, InvalidUserName),
            SignInCredentialsOutcome.InvalidPassword => Create(StatusCodes.Status400BadRequest, InvalidPassword),
            SignInCredentialsOutcome.AccessCodeNotRecognised => Create(StatusCodes.Status401Unauthorized, NotRecognised),
            SignInCredentialsOutcome.UserNameAlreadyUsed => Create(StatusCodes.Status409Conflict, UserNameAlreadyUsed),
            SignInCredentialsOutcome.ConcurrentChange =>
                Create(StatusCodes.Status409Conflict, CatalogErrors.ConcurrentChange),
            SignInCredentialsOutcome.NotSaved => Create(StatusCodes.Status503ServiceUnavailable, CredentialsNotSaved),
            _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, "Saved credentials are not an error.")
        };

    public static ApiException Ended() => Create(StatusCodes.Status401Unauthorized, SessionEnded);

    private static ApiException Create(int statusCode, string code) => new(statusCode, code, code);
}
