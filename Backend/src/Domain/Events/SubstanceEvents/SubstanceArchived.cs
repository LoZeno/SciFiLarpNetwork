namespace SciFiLarpNetwork.Backend.Domain.Events.SubstanceEvents;

public sealed record SubstanceArchived(Guid SubstanceId, DateTimeOffset OccurredAtUtc);
