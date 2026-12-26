namespace SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

/// <param name="EncryptionLevel">The level of its latest encryption; 0 when it was never encrypted.</param>
/// <param name="Version">The stream version of the folder's last addition, change or encryption.</param>
/// <param name="Encryptions">Its encryptions, oldest first; <see langword="null"/> when it was never encrypted.</param>
public sealed record StoredStorageFolder(
    Guid Id,
    Guid? ParentFolderId,
    string Name,
    string NormalizedName,
    int EncryptionLevel,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ChangedAtUtc,
    long Version,
    StoredEncryption[]? Encryptions = null);
