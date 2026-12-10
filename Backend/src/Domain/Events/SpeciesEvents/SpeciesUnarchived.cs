namespace SciFiLarpNetwork.Backend.Domain.Events.SpeciesEvents;

public sealed record SpeciesUnarchived(Guid SpeciesId, DateTimeOffset OccurredAtUtc);
