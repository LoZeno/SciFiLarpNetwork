namespace SciFiLarpNetwork.Backend.Application.NetworkSignIn;

/// <summary>Finds and ends the character sessions of a registered device.</summary>
public interface ICharacterSessionService
{
    /// <returns>The session the token belongs to, or <see langword="null"/> when the token is missing or unknown, the
    /// session ended or expired, or it belongs to another device.</returns>
    /// <remarks>It does not check that the device may still open the session's network. Character actions use the
    /// host's session check (<c>[RequireCharacterSession]</c>), which applies every session rule.</remarks>
    Task<CharacterSession?> FindAsync(string? token, Guid deviceId, CancellationToken cancellationToken = default);

    /// <summary>Ends every session of the device; a device without sessions is left unchanged.</summary>
    Task EndDeviceSessionsAsync(Guid deviceId, CancellationToken cancellationToken = default);
}
