namespace SciFiLarpNetwork.Backend.Application.NetworkSignIn;

/// <summary>Lets a character create its own username and password with a valid access code (SPEC-45).</summary>
public interface ISignInCredentialsService
{
    /// <summary>
    /// Saves the credentials of the access code's character, replacing any it had, and then signs it in to the network
    /// with them. The caller has already run the device check for the network.
    /// </summary>
    Task<SignInCredentialsResult> CreateAsync(
        Guid deviceId,
        Guid networkId,
        NewSignInCredentials credentials,
        CancellationToken cancellationToken = default);
}
