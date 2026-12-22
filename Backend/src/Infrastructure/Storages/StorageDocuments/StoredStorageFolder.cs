namespace SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

/// <param name="EncryptionLevel">0 until encryption comes (SPEC-22 row 84).</param>
/// <param name="Version">The stream version of the folder's last addition, change or removal.</param>
public sealed record StoredStorageFolder(
    Guid Id,
    Guid? ParentFolderId,
    string Name,
    string NormalizedName,
    int EncryptionLevel,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ChangedAtUtc,
    long Version,
    bool IsRemoved);
