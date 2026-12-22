namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <summary>The whole tree of a Storage, without the files' bodies.</summary>
/// <param name="StorageId">The Storage's own random identifier.</param>
public sealed record StorageDetails(
    Guid StorageId,
    IReadOnlyList<StorageFolderSummary> Folders,
    IReadOnlyList<StorageFileSummary> Files);
