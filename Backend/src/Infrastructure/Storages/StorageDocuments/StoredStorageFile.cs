using SciFiLarpNetwork.Backend.Domain.Storages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

/// <param name="MediaIds">The library media the body places, each once, in the order they first appear.</param>
/// <param name="EncryptionLevel">0 until encryption comes (SPEC-22 row 84).</param>
/// <param name="CopiedFrom">What the file was copied from; <see langword="null"/> for a file the player wrote.</param>
/// <param name="Version">The stream version of the file's last addition, change or removal.</param>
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
    bool IsRemoved);
