namespace SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;

public sealed record StorageFileRemoved(Guid StorageStreamId, Guid FileId, DateTimeOffset OccurredAtUtc);
