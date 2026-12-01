namespace SciFiLarpNetwork.Backend.Domain.Events.SubstanceTypeEvents;

public sealed record SubstanceTypeArchived(Guid SubstanceTypeId, DateTimeOffset OccurredAtUtc);
