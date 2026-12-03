namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

public sealed record DatapadArchived(Guid DatapadId, DateTimeOffset OccurredAtUtc);
