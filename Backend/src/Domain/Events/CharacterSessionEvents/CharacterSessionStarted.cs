namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;

/// <summary>A character signed in to a network on a registered device.</summary>
/// <param name="TokenHash">The SHA-256 hash of the random session token; the token itself is never stored.</param>
/// <param name="EventId">The event of the game day: the access code's, or one the character is registered for.</param>
/// <param name="AccessCodeId">The access-code stream of the card used, an id, never the code or its hash;
/// <see langword="null"/> for a username and password.</param>
/// <param name="AccessCodeVersion">The stream version of the card used; printing the card again ends the session.</param>
/// <param name="CredentialsId">The sign-in credentials used; <see langword="null"/> for an access card.</param>
/// <param name="GameDay">The game day the session belongs to; it ends with it at <paramref name="ExpiresAtUtc"/>.</param>
public sealed record CharacterSessionStarted(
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
