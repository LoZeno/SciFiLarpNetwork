namespace SciFiLarpNetwork.Backend.Domain.Events.CardIdentificationEvents;

/// <summary>The character left the screen before the wait ended.</summary>
public sealed record CardIdentificationStopped(Guid IdentificationId, Guid CharacterId, DateTimeOffset OccurredAtUtc);
