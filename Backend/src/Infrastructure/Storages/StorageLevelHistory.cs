using JasperFx.Events;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

/// <summary>
/// The changes of a Storage that can open or close a lock to a hacker. The Storage itself is the tree, under its own
/// <see cref="StorageDocument.StorageId"/>.
/// </summary>
internal static class StorageLevelHistory
{
    public static ContentLevelChange[] Of(StorageDocument storage) =>
        storage.LevelChanges.Length > 0
            ? storage.LevelChanges
            : ContentLevelHistory.StartOf(storage.StorageId, storage.ProtectionLevel, StorageTrees.CurrentNodes(storage));

    /// <param name="before">The document before <paramref name="e"/>; <see langword="null"/> for a new Storage.</param>
    /// <returns>
    /// The history without the changes of a removed file: it held nothing and cannot come back. A removed folder keeps its
    /// changes, because what was moved out of it may be open because of them.
    /// </returns>
    public static ContentLevelChange[] After(StorageDocument? before, IEvent e)
    {
        var changes = before is null ? [] : Of(before);
        return e.Data is StorageFileRemoved removed
            ? [.. changes.Where(change => change.NodeId != removed.FileId)]
            : ContentLevelHistory.With(changes, ChangeOf(before, e));
    }

    private static ContentLevelChange? ChangeOf(StorageDocument? before, IEvent e) =>
        e.Data switch
        {
            StorageCreated created => new ContentLevelChange(e.Version, created.StorageId, null, 0),
            StorageProtectionLevelChanged changed => new ContentLevelChange(e.Version, changed.StorageId, null, changed.Level),
            StorageFolderAdded added => new ContentLevelChange(e.Version, added.FolderId, added.ParentFolderId, 0),
            StorageFileAdded added => new ContentLevelChange(e.Version, added.FileId, added.ParentFolderId, 0),
            StorageItemMoved moved when NodeOf(before, moved.ItemId) is { } node =>
                new ContentLevelChange(e.Version, node.Id, moved.ParentFolderId, node.Level),
            StorageItemEncrypted encrypted when NodeOf(before, encrypted.ItemId) is { } node =>
                new ContentLevelChange(e.Version, node.Id, node.ParentId, encrypted.Level),
            StorageFolderRemoved removed => new ContentLevelChange(e.Version, removed.FolderId, null, 0, IsRemoved: true),
            _ => null
        };

    private static ContentNode? NodeOf(StorageDocument? storage, Guid itemId) =>
        StorageTrees.CurrentNodes(storage).FirstOrDefault(node => node.Id == itemId);
}
