namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;

/// <summary>A character signed in to a network on a registered device.</summary>
/// <param name="TokenHash">The SHA-256 hash of the random session token; the token itself is never stored.</param>
/// <param name="GameDay">The game day the session belongs to; it ends with it at <paramref name="ExpiresAtUtc"/>.</param>
public sealed record CharacterSessionStarted(
    Guid SessionId,
    string TokenHash,
    Guid CharacterId,
    Guid NetworkId,
    Guid DeviceId,
    DateOnly GameDay,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset OccurredAtUtc);
