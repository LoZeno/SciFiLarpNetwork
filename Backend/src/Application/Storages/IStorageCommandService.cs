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

    /// <summary>Adds a file. One written inside an encrypted folder is saved at the top of the Storage instead (SPEC-73).</summary>
    Task<StorageResult<SavedStorageItem>> AddFileAsync(StorageOwner owner, Guid requestId, NewStorageItem file,
        CancellationToken cancellationToken = default);

    Task<StorageResult<SavedStorageItem>> EditFileAsync(StorageOwner owner, Guid requestId, Guid fileId,
        StorageItemEdit edit, CancellationToken cancellationToken = default);

    /// <summary>
    /// Moves a folder or file. The levels the player saw are compared with the levels now, and different ones answer
    /// <see cref="StorageOutcome.EncryptionLevelsChanged"/>. A move by which a file gains a level uses up an approved request
    /// for that move; without one it answers <see cref="StorageOutcome.EncryptionNeeded"/>.
    /// </summary>
    Task<StorageResult<SavedStorageItem>> MoveAsync(StorageOwner owner, StorageAction action, Guid requestId, Guid itemId,
        StorageItemMove move, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gives a folder, a file or the Storage itself the level of the approved encryption request, and uses the request up. An item that changed,
    /// or whose levels changed, since the owner saw them answers <see cref="StorageOutcome.EncryptionLevelsChanged"/> and
    /// leaves the approval usable; an item removed meanwhile answers <see cref="StorageOutcome.NotFound"/> and cancels the
    /// encryption request.
    /// </summary>
    Task<StorageResult<SavedStorageItem>> EncryptAsync(StorageOwner owner, StorageAction action, Guid requestId, Guid itemId,
        StorageItemEncryption encryption, CancellationToken cancellationToken = default);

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
