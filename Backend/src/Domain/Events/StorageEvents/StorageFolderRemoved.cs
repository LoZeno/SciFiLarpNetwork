namespace SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;

public sealed record StorageFolderRemoved(Guid StorageStreamId, Guid FolderId, DateTimeOffset OccurredAtUtc);
