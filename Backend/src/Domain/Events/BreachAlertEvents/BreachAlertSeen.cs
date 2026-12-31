namespace SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;

/// <summary>The defender closed the notice of the alert or opened it on the Computer screen, so it is not new on any device.</summary>
public sealed record BreachAlertSeen(Guid AlertId, Guid DefenderId, Guid NetworkId, DateTimeOffset OccurredAtUtc);
