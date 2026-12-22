namespace SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;

public sealed record StorageFolderRenamed(
    Guid StorageStreamId,
    Guid FolderId,
    string Name,
    string NormalizedName,
    DateTimeOffset OccurredAtUtc);
