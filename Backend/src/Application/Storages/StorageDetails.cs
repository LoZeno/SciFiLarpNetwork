namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <summary>The whole tree of a Storage, without the files' bodies.</summary>
/// <param name="StorageId">The Storage's own random identifier.</param>
/// <param name="ProtectionLevel">The level of the Storage itself; 0 while it is not protected.</param>
public sealed record StorageDetails(
    Guid StorageId,
    int ProtectionLevel,
    IReadOnlyList<StorageFolderSummary> Folders,
    IReadOnlyList<StorageFileSummary> Files);
