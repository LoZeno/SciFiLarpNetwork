using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Storages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

/// <summary>
/// A character's Storage on one network, with its current folders and files. Of a removed folder or file only the
/// identifier is kept, for the latest <see cref="StorageRules.RemovedIdsKept"/> of each, since the event stream already
/// holds its history. A removed folder also stays in <see cref="LevelChanges"/>.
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
    /// <summary>The level of the Storage itself (SPEC-69), which the top of its tree opens at.</summary>
    public int ProtectionLevel { get; init; }

    /// <summary>The stream version of the last change of <see cref="ProtectionLevel"/>, or of the first event.</summary>
    public long LevelVersion { get; init; } = 1;

    /// <summary>
    /// The stream version of the last change that raised <see cref="ProtectionLevel"/>, or 0. It closes the node to a hacker
    /// who opened it before.
    /// </summary>
    public long LevelRaisedVersion { get; init; }

    /// <summary>
    /// Every change that can open or close a lock, oldest first, without those of removed files. Read it with
    /// <see cref="StorageLevelHistory"/>: documents stored before WEBFORM-11 have none.
    /// </summary>
    public ContentLevelChange[] LevelChanges { get; init; } = [];

    /// <summary>The Storage stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
