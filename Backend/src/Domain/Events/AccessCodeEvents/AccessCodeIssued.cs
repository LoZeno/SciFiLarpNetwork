namespace SciFiLarpNetwork.Backend.Domain.Events.AccessCodeEvents;

/// <summary>A new access card was printed for the character at the event; its code replaces the previous one.</summary>
/// <remarks>Holds neither the code nor its hash: the audit trail never carries either.</remarks>
public sealed record AccessCodeIssued(Guid EventId, Guid CharacterId, DateTimeOffset OccurredAtUtc);
