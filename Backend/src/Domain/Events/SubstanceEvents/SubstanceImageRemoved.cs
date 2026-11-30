namespace SciFiLarpNetwork.Backend.Domain.Events.SubstanceEvents;

public sealed record SubstanceImageRemoved(Guid SubstanceId, DateTimeOffset OccurredAtUtc);
