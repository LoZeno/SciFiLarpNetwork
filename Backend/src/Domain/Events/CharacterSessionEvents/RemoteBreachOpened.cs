namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;

/// <summary>
/// The signed-in character opened another network through a bridge (SPEC-50). It is in the stream of the character session, so
/// that a remote breach and the end of its session cannot be saved at the same moment without one seeing the other; the
/// events of the hacking session and the breach have the facts.
/// </summary>
public sealed record RemoteBreachOpened(
    Guid SessionId,
    Guid HackingSessionId,
    Guid NetworkId,
    DateTimeOffset OccurredAtUtc);
