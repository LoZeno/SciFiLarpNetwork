using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

/// <summary>
/// Each folder and file records the stream version of its own last change (<see cref="IEvent.Version"/>), so a change to
/// one of them is checked against that version only. The media in use and the item count are worked out again after every
/// event from the current folders and files.
/// </summary>
public partial class StorageProjection : SingleStreamProjection<StorageDocument, Guid>
{
    public StorageProjection()
    {
        IncludeType<StorageCreated>();
        IncludeType<StorageFolderAdded>();
        IncludeType<StorageFolderRenamed>();
        IncludeType<StorageItemMoved>();
        IncludeType<StorageFolderRemoved>();
        IncludeType<StorageFileAdded>();
        IncludeType<StorageFileEdited>();
        IncludeType<StorageFileRemoved>();
        IncludeType<StorageItemEncrypted>();
        IncludeType<StorageProtectionLevelChanged>();
    }

    public override StorageDocument? Evolve(StorageDocument? snapshot, Guid id, IEvent e) =>
        WithEvent(snapshot, e) is { } evolved
            ? WithDerivedValues(evolved) with { LevelChanges = StorageLevelHistory.After(snapshot, e) }
            : null;

    /// <summary>Not named <c>Apply</c>: Marten refuses a projection that has both <c>Evolve</c> and convention methods.</summary>
    private static StorageDocument? WithEvent(StorageDocument? snapshot, IEvent e) =>
        e.Data switch
        {
            StorageCreated created => new StorageDocument(
                created.StorageStreamId,
                created.StorageId,
                created.CharacterId,
                created.NetworkId,
                [],
                [],
                [],
                CurrentItemCount: 0,
                [],
                []),
            StorageFolderAdded added when snapshot is not null => snapshot with
            {
                Folders =
                [
                    .. snapshot.Folders,
                    new StoredStorageFolder(added.FolderId, added.ParentFolderId, added.Name, added.NormalizedName,
                        EncryptionLevel: 0, added.OccurredAtUtc, added.OccurredAtUtc, e.Version)
                ]
            },
            StorageFolderRenamed renamed when snapshot is not null => snapshot with
            {
                Folders = ReplaceFolder(snapshot, renamed.FolderId, folder => folder with
                {
                    Name = renamed.Name,
                    NormalizedName = renamed.NormalizedName,
                    ChangedAtUtc = renamed.OccurredAtUtc,
                    Version = e.Version
                })
            },
            StorageItemMoved moved when snapshot is not null => snapshot with
            {
                Folders = ReplaceFolder(snapshot, moved.ItemId,
                    folder => folder with { ParentFolderId = moved.ParentFolderId, Version = e.Version }),
                Files = ReplaceFile(snapshot, moved.ItemId,
                    file => file with { ParentFolderId = moved.ParentFolderId, Version = e.Version })
            },
            StorageItemEncrypted encrypted when snapshot is not null => snapshot with
            {
                Folders = ReplaceFolder(snapshot, encrypted.ItemId, folder => folder with
                {
                    EncryptionLevel = encrypted.Level,
                    Encryptions = WithEncryption(folder.Encryptions, encrypted),
                    Version = e.Version
                }),
                Files = ReplaceFile(snapshot, encrypted.ItemId, file => file with
                {
                    EncryptionLevel = encrypted.Level,
                    Encryptions = WithEncryption(file.Encryptions, encrypted),
                    Version = e.Version
                })
            },
            StorageProtectionLevelChanged changed when snapshot is not null => snapshot with
            {
                ProtectionLevel = changed.Level,
                LevelVersion = e.Version,
                LevelRaisedVersion = changed.Level > snapshot.ProtectionLevel ? e.Version : snapshot.LevelRaisedVersion
            },
            StorageFolderRemoved removed when snapshot is not null => snapshot with
            {
                Folders = [.. snapshot.Folders.Where(folder => folder.Id != removed.FolderId)],
                RemovedFolderIds = Remembered(snapshot.RemovedFolderIds, removed.FolderId)
            },
            StorageFileAdded added when snapshot is not null => snapshot with
            {
                Files =
                [
                    .. snapshot.Files,
                    new StoredStorageFile(added.FileId, added.ParentFolderId, added.Title, added.NormalizedTitle, added.Body,
                        EncryptionLevel: 0, [.. added.MediaIds], added.CopiedFrom, added.OccurredAtUtc, added.OccurredAtUtc,
                        e.Version)
                ]
            },
            StorageFileEdited edited when snapshot is not null => snapshot with
            {
                Files = ReplaceFile(snapshot, edited.FileId, file => file with
                {
                    Title = edited.Title,
                    NormalizedTitle = edited.NormalizedTitle,
                    Body = edited.Body,
                    MediaIds = [.. edited.MediaIds],
                    ChangedAtUtc = edited.OccurredAtUtc,
                    Version = e.Version
                })
            },
            StorageFileRemoved removed when snapshot is not null => snapshot with
            {
                Files = [.. snapshot.Files.Where(file => file.Id != removed.FileId)],
                RemovedFileIds = Remembered(snapshot.RemovedFileIds, removed.FileId)
            },
            _ => snapshot
        };

    private static StoredStorageFolder[] ReplaceFolder(StorageDocument storage, Guid folderId,
        Func<StoredStorageFolder, StoredStorageFolder> change) =>
        [.. storage.Folders.Select(folder => folder.Id == folderId ? change(folder) : folder)];

    private static StoredStorageFile[] ReplaceFile(StorageDocument storage, Guid fileId,
        Func<StoredStorageFile, StoredStorageFile> change) =>
        [.. storage.Files.Select(file => file.Id == fileId ? change(file) : file)];

    private static StoredEncryption[] WithEncryption(StoredEncryption[]? earlier, StorageItemEncrypted encrypted) =>
        [.. earlier ?? [], new StoredEncryption(encrypted.HelperCharacterId, encrypted.Level, encrypted.OccurredAtUtc)];

    private static Guid[] Remembered(Guid[] removedIds, Guid removedId) =>
        [.. removedIds.TakeLast(StorageRules.RemovedIdsKept - 1), removedId];

    private static StorageDocument WithDerivedValues(StorageDocument storage) =>
        storage with
        {
            MediaIds = [.. storage.Files.SelectMany(file => file.MediaIds).Distinct()],
            CurrentItemCount = storage.Files.Length + storage.Folders.Length
        };
}
