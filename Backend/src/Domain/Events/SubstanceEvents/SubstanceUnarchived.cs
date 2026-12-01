namespace SciFiLarpNetwork.Backend.Domain.Events.SubstanceEvents;

public sealed record SubstanceUnarchived(Guid SubstanceId, DateTimeOffset OccurredAtUtc);
