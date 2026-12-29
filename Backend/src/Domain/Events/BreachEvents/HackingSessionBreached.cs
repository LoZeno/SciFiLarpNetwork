namespace SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;

/// <summary>
/// The network of a hacking session opened. It is in the stream of the session, so that a breach and the end of its
/// session cannot be saved at the same moment without one seeing the other; <see cref="BreachStarted"/> has the facts.
/// </summary>
public sealed record HackingSessionBreached(Guid SessionId, Guid BreachId, DateTimeOffset OccurredAtUtc);
