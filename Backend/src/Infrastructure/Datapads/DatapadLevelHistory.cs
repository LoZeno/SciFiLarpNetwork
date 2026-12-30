using JasperFx.Events;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>The changes of a datapad that can open or close a lock.</summary>
internal static class DatapadLevelHistory
{
    public static ContentLevelChange[] Of(DatapadDocument datapad) =>
        datapad.LevelChanges.Length > 0
            ? datapad.LevelChanges
            : ContentLevelHistory.StartOf(datapad.Id, datapad.HackingDifficulty, DatapadTrees.CurrentNodes(datapad));

    /// <param name="before">The document before <paramref name="e"/>; <see langword="null"/> for a new datapad.</param>
    public static ContentLevelChange[] After(DatapadDocument? before, IEvent e) =>
        ContentLevelHistory.With(before is null ? [] : Of(before), ChangeOf(before, e));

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
