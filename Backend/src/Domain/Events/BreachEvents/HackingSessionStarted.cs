namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <summary>A hacker was let in to the hacking access of a network on a device. The breach comes later.</summary>
/// <param name="TokenHash">The SHA-256 hash of the session token.</param>
/// <param name="AccessCodeId">The card the hacker used; <see langword="null"/> for credentials.</param>
/// <param name="CredentialsId">The credentials the hacker used; <see langword="null"/> for a card.</param>
public sealed record HackingSessionStarted(
    Guid SessionId,
    string TokenHash,
    Guid CharacterId,
    Guid NetworkId,
    Guid DeviceId,
    Guid EventId,
    Guid? AccessCodeId,
    long? AccessCodeVersion,
    Guid? CredentialsId,
    DateOnly GameDay,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset OccurredAtUtc);
