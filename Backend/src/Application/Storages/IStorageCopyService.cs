namespace SciFiLarpNetwork.Backend.Application.Storages;

/// <summary>
/// <b>Save to Storage</b>: copies a message, an attachment or a datapad file to the top folder of the owner's Storage on
/// the network. A title already used there takes the first free numbered suffix. Each save carries a client request id: the
/// same id again returns the first copy, and a new id makes a new copy.
/// </summary>
public interface IStorageCopyService
{
    Task<StorageResult<SavedStorageItem>> CopyAsync(StorageOwner owner, Guid requestId, StorageCopy copy,
        CancellationToken cancellationToken = default);
}
