using JasperFx.Events;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>Keeps the changes of a datapad that can open or close a lock, which <see cref="ContentTreeAccess"/> reads.</summary>
internal static class DatapadLevelHistory
{
    /// <summary>
    /// A document stored before the history was kept has none. Nobody had hacked anything then, so its present tree is a
    /// complete start.
    /// </summary>
    public static ContentLevelChange[] Of(DatapadDocument datapad) =>
        datapad.LevelChanges.Length > 0
            ? datapad.LevelChanges
            :
            [
                new ContentLevelChange(0, datapad.Id, null, datapad.HackingDifficulty),
                .. DatapadTrees.CurrentNodes(datapad).Select(node =>
                    new ContentLevelChange(0, node.Id, node.ParentId, node.Level))
            ];

    /// <param name="before">The document before <paramref name="e"/>; <see langword="null"/> for a new datapad.</param>
    public static ContentLevelChange[] After(DatapadDocument? before, IEvent e)
    {
        ContentLevelChange[] changes = before is null ? [] : Of(before);
        return ChangeOf(before, e) is { } change && !IsKnown(changes, change) ? [.. changes, change] : changes;
    }

    /// <summary>Whether the node already has this level and place, as after a new name or text.</summary>
    private static bool IsKnown(ContentLevelChange[] changes, ContentLevelChange change) =>
        changes.LastOrDefault(known => known.NodeId == change.NodeId) is { } last
        && last with { Version = change.Version, Encryption = change.Encryption } == change;

    private static ContentLevelChange? ChangeOf(DatapadDocument? before, IEvent e) =>
        e.Data switch
        {
            DatapadCreated created => new ContentLevelChange(e.Version, created.DatapadId, null, created.HackingDifficulty),
            DatapadDetailsChanged changed =>
                new ContentLevelChange(e.Version, changed.DatapadId, null, changed.HackingDifficulty),
            DatapadFolderAdded added =>
                new ContentLevelChange(e.Version, added.FolderId, added.ParentFolderId, added.EncryptionLevel),
            DatapadFolderEdited edited =>
                new ContentLevelChange(e.Version, edited.FolderId, edited.ParentFolderId, edited.EncryptionLevel),
            DatapadFolderRemoved removed => new ContentLevelChange(e.Version, removed.FolderId, null, 0, IsRemoved: true),
            DatapadFolderRestored restored =>
                new ContentLevelChange(e.Version, restored.FolderId, restored.ParentFolderId, restored.EncryptionLevel),
            DatapadFileAdded added =>
                new ContentLevelChange(e.Version, added.FileId, added.ParentFolderId, added.EncryptionLevel),
            DatapadFileEdited edited =>
                new ContentLevelChange(e.Version, edited.FileId, edited.ParentFolderId, edited.EncryptionLevel),
            DatapadFileRemoved removed => new ContentLevelChange(e.Version, removed.FileId, null, 0, IsRemoved: true),
            DatapadFileRestored restored =>
                new ContentLevelChange(e.Version, restored.FileId, restored.ParentFolderId, restored.EncryptionLevel),
            DatapadItemEncrypted encrypted =>
                new ContentLevelChange(e.Version, encrypted.ItemId, ParentOf(before, encrypted.ItemId), encrypted.Level)
                {
                    Encryption = new ContentEncryption(encrypted.Player.CharacterId, encrypted.OpenItemIds,
                        encrypted.PassedItemIds)
                },
            _ => null
        };

    private static Guid? ParentOf(DatapadDocument? datapad, Guid itemId) =>
        datapad is null
            ? null
            : DatapadTrees.CurrentNodes(datapad).FirstOrDefault(node => node.Id == itemId)?.ParentId;
}
