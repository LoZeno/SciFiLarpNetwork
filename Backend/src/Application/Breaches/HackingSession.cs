namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>
/// A hacker let in to the hacking access of a network on one device (SPEC-68). It is no character session, but a remote breach
/// belongs to one.
/// </summary>
/// <param name="CharacterName">Only for the server's own log: no answer to a hacker holds it.</param>
/// <param name="BreachId">The open breach; <see langword="null"/> until the network opens.</param>
public sealed record HackingSession(
    Guid SessionId,
    Guid CharacterId,
    string CharacterName,
    Guid NetworkId,
    Guid DeviceId,
    DateTimeOffset ExpiresAtUtc,
    Guid? BreachId)
{
    /// <summary>Whether the network was opened through a bridge (SPEC-50).</summary>
    public bool IsRemote { get; init; }
}
