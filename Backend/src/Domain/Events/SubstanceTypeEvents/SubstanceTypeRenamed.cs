namespace SciFiLarpNetwork.Backend.Domain.Events.SubstanceTypeEvents;

public sealed record SubstanceTypeRenamed(Guid SubstanceTypeId, string Name, string NormalizedName, DateTimeOffset OccurredAtUtc);
