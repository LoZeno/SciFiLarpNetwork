namespace SciFiLarpNetwork.Backend.Application.NetworkSignIn;

/// <param name="SignIn">The sign-in with the new credentials, which can be refused; only when they were saved.</param>
public sealed record SignInCredentialsResult(SignInCredentialsOutcome Outcome, NetworkSignInResult? SignIn)
{
    public static SignInCredentialsResult Failure(SignInCredentialsOutcome outcome) => new(outcome, null);
}
