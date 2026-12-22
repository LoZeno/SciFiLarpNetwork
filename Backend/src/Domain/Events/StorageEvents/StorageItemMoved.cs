namespace SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;

/// <summary>A folder or a file moved to another folder.</summary>
/// <param name="ParentFolderId">The folder it moved into; <see langword="null"/> for the top of the Storage.</param>
public sealed record StorageItemMoved(
    Guid StorageStreamId,
    Guid ItemId,
    Guid? ParentFolderId,
    DateTimeOffset OccurredAtUtc);
