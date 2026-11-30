namespace SciFiLarpNetwork.Backend.Domain.Events.SubstanceTypeEvents;

public sealed record SubstanceTypeUnarchived(Guid SubstanceTypeId, DateTimeOffset OccurredAtUtc);
