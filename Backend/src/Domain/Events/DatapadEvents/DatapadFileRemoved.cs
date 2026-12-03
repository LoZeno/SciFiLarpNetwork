namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

public sealed record DatapadFileRemoved(Guid DatapadId, Guid FileId, DateTimeOffset OccurredAtUtc);
