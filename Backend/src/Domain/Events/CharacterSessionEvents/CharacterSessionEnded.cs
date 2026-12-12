namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;

/// <summary>A character session ended, because its device opened a sign-in screen or signed in again.</summary>
public sealed record CharacterSessionEnded(Guid SessionId, DateTimeOffset OccurredAtUtc);
