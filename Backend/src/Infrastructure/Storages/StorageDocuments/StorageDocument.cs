namespace SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

/// <summary>
/// A character's Storage on one network, with every folder and file it ever had. Removed ones are kept and marked so
/// their identifiers are never used again; a removed file keeps no body and no media, since the event stream already holds
/// its history.
/// </summary>
/// <param name="Id">The stream, made from the character and the network (see <c>StorageRules.StreamId</c>).</param>
/// <param name="StorageId">The Storage's own random identifier.</param>
/// <param name="MediaIds">The library media the current files use, each once.</param>
/// <param name="CurrentItemCount">How many folders and files are not removed.</param>
public sealed record StorageDocument(
    Guid Id,
    Guid StorageId,
    Guid CharacterId,
    Guid NetworkId,
    StoredStorageFolder[] Folders,
    StoredStorageFile[] Files,
    Guid[] MediaIds,
    int CurrentItemCount)
{
    /// <summary>The Storage stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
