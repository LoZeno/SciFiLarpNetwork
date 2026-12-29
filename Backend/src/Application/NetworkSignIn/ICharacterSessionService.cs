using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;

namespace SciFiLarpNetwork.Backend.Application.NetworkSignIn;

/// <summary>Finds and ends the character sessions of a registered device.</summary>
public interface ICharacterSessionService
{
    /// <returns>The session the token belongs to, or <see langword="null"/> when the token is missing or unknown, the
    /// session ended or expired, it belongs to another device, the sign-in rules no longer let its character in, or
    /// the access card or credentials it was opened with were replaced or removed. A session of this device that
    /// expired or no longer passes the rules or that check is ended, so it stays refused.</returns>
    /// <remarks>It does not check that the device may still open the session's network. Character actions use the
    /// host's session check (<c>[RequireCharacterSession]</c>), which applies every session rule.</remarks>
    Task<CharacterSession?> FindAsync(string? token, Guid deviceId, CancellationToken cancellationToken = default);

    /// <summary>Ends every session of the device for <paramref name="reason"/>, hacking sessions too (SPEC-68); a device
    /// without sessions is left unchanged.</summary>
    Task EndDeviceSessionsAsync(
        Guid deviceId,
        CharacterSessionEndReason reason,
        CancellationToken cancellationToken = default);
}
