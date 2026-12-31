namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>
/// The hacking sessions of a registered device (SPEC-68). The caller has already run the device check for the network.
/// </summary>
public interface IHackingSessionService
{
    /// <summary>
    /// Lets a hacker in to the hacking access of any network of the device. It first ends every session of the device, so a
    /// refusal leaves none behind. A network without protection is breached at once.
    /// </summary>
    /// <param name="accessCode">The access card's code, typed in any case, with or without hyphens and spaces.</param>
    Task<HackingAccessResult> StartWithAccessCodeAsync(Guid deviceId, Guid networkId, string accessCode,
        CancellationToken cancellationToken = default);

    /// <summary>As <see cref="StartWithAccessCodeAsync"/>, but only for a network the character has.</summary>
    Task<HackingAccessResult> StartWithPasswordAsync(Guid deviceId, Guid networkId, string userName, string password,
        CancellationToken cancellationToken = default);

    /// <summary>Finds the live session of a request, and counts the request as contact from the page.</summary>
    /// <returns><see langword="null"/> when the token is missing or unknown, or the session belongs to another device or is
    /// over. A session found to be over is ended, with its breach.</returns>
    /// <remarks>It does not check that the device may still open the session's network.</remarks>
    Task<HackingSession?> FindAsync(string? token, Guid deviceId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds the open remote breach of a character session (SPEC-50), which the caller has already checked. Of the breached
    /// network, only being disabled ends the breach: neither the bridge nor the device's registration is checked.
    /// </summary>
    /// <param name="isContact">Whether the request comes from the page of the breach, and so counts as contact.</param>
    Task<RemoteBreach?> FindRemoteAsync(Guid characterSessionId, bool isContact, CancellationToken cancellationToken = default);

    /// <summary>Ends the remote breach of a character session, when it has one. The character stays signed in.</summary>
    Task LeaveRemoteAsync(Guid characterSessionId, CancellationToken cancellationToken = default);
}
