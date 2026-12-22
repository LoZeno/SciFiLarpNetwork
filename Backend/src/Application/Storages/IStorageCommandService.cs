namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <summary>
/// Changes the owner's Storage on the network by the shared tree rules. Each command carries a client request id,
/// recognised before every other rule: the same id and content again returns the first result and changes nothing more.
/// A change to a folder or file that changed since it was read answers <see cref="StorageOutcome.ChangedSinceRead"/>.
/// </summary>
public interface IStorageCommandService
{
    Task<StorageResult<SavedStorageItem>> AddFolderAsync(StorageOwner owner, Guid requestId, NewStorageItem folder,
        CancellationToken cancellationToken = default);

    Task<StorageResult<SavedStorageItem>> RenameFolderAsync(StorageOwner owner, Guid requestId, Guid folderId,
        StorageItemEdit edit, CancellationToken cancellationToken = default);

    Task<StorageResult<SavedStorageItem>> AddFileAsync(StorageOwner owner, Guid requestId, NewStorageItem file,
        CancellationToken cancellationToken = default);

    Task<StorageResult<SavedStorageItem>> EditFileAsync(StorageOwner owner, Guid requestId, Guid fileId,
        StorageItemEdit edit, CancellationToken cancellationToken = default);

    /// <param name="parentFolderId">The folder to move into; <see langword="null"/> for the top of the Storage.</param>
    Task<StorageResult<SavedStorageItem>> MoveAsync(StorageOwner owner, StorageAction action, Guid requestId, Guid itemId,
        long expectedVersion, Guid? parentFolderId, CancellationToken cancellationToken = default);

    /// <summary>Removes a file, or a folder that holds nothing.</summary>
    Task<StorageResult<SavedStorageItem>> RemoveAsync(StorageOwner owner, StorageAction action, Guid requestId, Guid itemId,
        long expectedVersion, CancellationToken cancellationToken = default);

    /// <summary>
    /// Settles a request whose answer never arrived: gives its first result when it succeeded, and otherwise makes sure
    /// a late copy of it is refused.
    /// </summary>
    Task<StorageResult<ClosedStorageRequest>> CloseRequestAsync(StorageOwner owner, StorageAction action, Guid requestId,
        CancellationToken cancellationToken = default);
}
