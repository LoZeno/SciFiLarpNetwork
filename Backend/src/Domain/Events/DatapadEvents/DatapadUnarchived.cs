namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

public sealed record DatapadUnarchived(Guid DatapadId, DateTimeOffset OccurredAtUtc);
