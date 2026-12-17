namespace SciFiLarpNetwork.Backend.Application.NetworkSignIn;

/// <summary>
/// Signs a character in to a network on a registered device (SPEC-43). The caller has already run the device check for
/// the network. Every attempt first ends the device's character sessions, so a refusal leaves none behind.
/// </summary>
public interface INetworkSignInService
{
    /// <param name="accessCode">The access card's code, typed in any case, with or without hyphens and spaces.</param>
    Task<NetworkSignInResult> SignInWithAccessCodeAsync(
        Guid deviceId,
        Guid networkId,
        string accessCode,
        CancellationToken cancellationToken = default);

    /// <summary>Signs in with the character's own credentials (SPEC-45), at any event it is registered for today.</summary>
    Task<NetworkSignInResult> SignInWithPasswordAsync(
        Guid deviceId,
        Guid networkId,
        string userName,
        string password,
        CancellationToken cancellationToken = default);
}
