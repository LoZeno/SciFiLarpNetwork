using SciFiLarpNetwork.Backend.Domain.Storages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

/// <param name="MediaIds">The library media the body places, each once, in the order they first appear.</param>
/// <param name="EncryptionLevel">The level of its latest encryption; 0 when it was never encrypted.</param>
/// <param name="CopiedFrom">What the file was copied from; <see langword="null"/> for a file the player wrote.</param>
/// <param name="Version">The stream version of the file's last addition, change or encryption.</param>
/// <param name="Encryptions">Its encryptions, oldest first; <see langword="null"/> when it was never encrypted.</param>
public sealed record StoredStorageFile(
    Guid Id,
    Guid? ParentFolderId,
    string Title,
    string NormalizedTitle,
    string Body,
    int EncryptionLevel,
    Guid[] MediaIds,
    StorageCopySource? CopiedFrom,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ChangedAtUtc,
    long Version,
    StoredEncryption[]? Encryptions = null);
