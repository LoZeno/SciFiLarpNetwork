namespace SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;

/// <summary>An administrator removed the character's sign-in credentials.</summary>
public sealed record CharacterCredentialsRemoved(Guid CharacterId, Guid CredentialsId, DateTimeOffset OccurredAtUtc);
