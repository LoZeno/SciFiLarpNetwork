using SciFiLarpNetwork.Backend.Domain.Storages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

/// <summary>
/// A character's Storage on one network, with its current folders and files. Of a removed folder or file only the
/// identifier is kept, for the latest <see cref="StorageRules.RemovedIdsKept"/> of each, since the event stream already
/// holds its history.
/// </summary>
/// <param name="Id">The stream, made from the character and the network (see <c>StorageRules.StreamId</c>).</param>
/// <param name="StorageId">The Storage's own random identifier.</param>
/// <param name="MediaIds">The library media the current files use, each once.</param>
/// <param name="CurrentItemCount">How many folders and files the Storage holds.</param>
/// <param name="RemovedFolderIds">The latest removed folders, oldest first.</param>
/// <param name="RemovedFileIds">The latest removed files, oldest first.</param>
public sealed record StorageDocument(
    Guid Id,
    Guid StorageId,
    Guid CharacterId,
    Guid NetworkId,
    StoredStorageFolder[] Folders,
    StoredStorageFile[] Files,
    Guid[] MediaIds,
    int CurrentItemCount,
    Guid[] RemovedFolderIds,
    Guid[] RemovedFileIds)
{
    /// <summary>The Storage stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
