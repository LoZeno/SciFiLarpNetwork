namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <summary>
/// A hacker was let in to the hacking access of a network on a device, and the breach comes later; or a signed-in hacker
/// opened a network through a bridge (SPEC-50), and the breach is in the same commit.
/// </summary>
/// <param name="TokenHash">The SHA-256 hash of the session token; <see langword="null"/> for a remote breach.</param>
/// <param name="AccessCodeId">The card the hacker used; <see langword="null"/> for credentials and for a remote breach.</param>
/// <param name="CredentialsId">The credentials the hacker used; <see langword="null"/> for a card and for a remote
/// breach.</param>
public sealed record HackingSessionStarted(
    Guid SessionId,
    string? TokenHash,
    Guid CharacterId,
    Guid NetworkId,
    Guid DeviceId,
    Guid EventId,
    Guid? AccessCodeId,
    long? AccessCodeVersion,
    Guid? CredentialsId,
    DateOnly GameDay,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset OccurredAtUtc)
{
    /// <summary>The character session that a remote breach belongs to; otherwise <see langword="null"/>.</summary>
    public Guid? CharacterSessionId { get; init; }
}
