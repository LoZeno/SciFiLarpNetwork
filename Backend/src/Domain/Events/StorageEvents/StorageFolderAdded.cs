namespace SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;

/// <param name="ParentFolderId">The folder holding it; <see langword="null"/> at the top of the Storage.</param>
public sealed record StorageFolderAdded(
    Guid StorageStreamId,
    Guid FolderId,
    Guid? ParentFolderId,
    string Name,
    string NormalizedName,
    DateTimeOffset OccurredAtUtc);
