namespace SciFiLarpNetwork.Backend.Domain.Events.SpeciesEvents;

public sealed record SpeciesArchived(Guid SpeciesId, DateTimeOffset OccurredAtUtc);
