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
    public static ContentLevelChange[] After(StorageDocument? before, IEvent e) =>
        ContentLevelHistory.With(before is null ? [] : Of(before), ChangeOf(before, e));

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
            StorageFileRemoved removed => new ContentLevelChange(e.Version, removed.FileId, null, 0, IsRemoved: true),
            _ => null
        };

    private static ContentNode? NodeOf(StorageDocument? storage, Guid itemId) =>
        StorageTrees.CurrentNodes(storage).FirstOrDefault(node => node.Id == itemId);
}
