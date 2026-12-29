using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>
/// Each folder and file records the stream version of its own last change (<see cref="IEvent.Version"/>), so an edit of
/// one of them is checked against that version only. The search text and the media in use are worked out again after
/// every event from the current folders and files.
/// </summary>
public partial class DatapadProjection : SingleStreamProjection<DatapadDocument, Guid>
{
    public DatapadProjection()
    {
        IncludeType<DatapadCreated>();
        IncludeType<DatapadDetailsChanged>();
        IncludeType<DatapadArchived>();
        IncludeType<DatapadUnarchived>();
        IncludeType<DatapadFolderAdded>();
        IncludeType<DatapadFolderEdited>();
        IncludeType<DatapadFolderRemoved>();
        IncludeType<DatapadFolderRestored>();
        IncludeType<DatapadFileAdded>();
        IncludeType<DatapadFileEdited>();
        IncludeType<DatapadFileRemoved>();
        IncludeType<DatapadFileRestored>();
        IncludeType<DatapadItemEncrypted>();
    }

    public override DatapadDocument? Evolve(DatapadDocument? snapshot, Guid id, IEvent e) =>
        WithEvent(snapshot, e) is { } evolved
            ? WithDerivedValues(evolved) with { LevelChanges = DatapadLevelHistory.After(snapshot, e) }
            : null;

    /// <summary>Not named <c>Apply</c>: Marten refuses a projection that has both <c>Evolve</c> and convention methods.</summary>
    private static DatapadDocument? WithEvent(DatapadDocument? snapshot, IEvent e) =>
        e.Data switch
        {
            DatapadCreated created => DatapadDocument.New(created, e.Version),
            DatapadDetailsChanged changed when snapshot is not null => snapshot with
            {
                Name = changed.Name,
                NormalizedName = changed.NormalizedName,
                Description = changed.Description,
                AccessCode = changed.AccessCode,
                HackingDifficulty = changed.HackingDifficulty,
                IsReadWrite = changed.IsReadWrite,
                DetailsVersion = e.Version
            },
            DatapadArchived when snapshot is not null => snapshot with { IsArchived = true },
            DatapadUnarchived when snapshot is not null => snapshot with { IsArchived = false },
            DatapadFolderAdded added when snapshot is not null => snapshot with
            {
                Folders =
                [
                    .. snapshot.Folders,
                    new StoredDatapadFolder(added.FolderId, added.ParentFolderId, added.Name, added.NormalizedName,
                        added.EncryptionLevel, added.OccurredAtUtc, e.Version, IsRemoved: false)
                ]
            },
            DatapadFolderEdited edited when snapshot is not null => snapshot with
            {
                Folders = ReplaceFolder(snapshot, edited.FolderId, folder => folder with
                {
                    ParentFolderId = edited.ParentFolderId,
                    Name = edited.Name,
                    NormalizedName = edited.NormalizedName,
                    EncryptionLevel = edited.EncryptionLevel,
                    Version = e.Version
                })
            },
            DatapadFolderRemoved removed when snapshot is not null => snapshot with
            {
                Folders = ReplaceFolder(snapshot, removed.FolderId, folder => folder with
                {
                    IsRemoved = true,
                    Version = e.Version,
                    Removal = Removal(snapshot, DatapadTrees.ToNode(folder), removed.Player, removed.OccurredAtUtc, e)
                })
            },
            DatapadFolderRestored restored when snapshot is not null => snapshot with
            {
                Folders = ReplaceFolder(snapshot, restored.FolderId, folder => folder with
                {
                    ParentFolderId = restored.ParentFolderId,
                    Name = restored.Name,
                    NormalizedName = restored.NormalizedName,
                    EncryptionLevel = restored.EncryptionLevel,
                    Version = e.Version,
                    IsRemoved = false,
                    Removal = null
                })
            },
            DatapadFileAdded added when snapshot is not null => snapshot with
            {
                Files =
                [
                    .. snapshot.Files,
                    new StoredDatapadFile(added.FileId, added.ParentFolderId, added.Title, added.NormalizedTitle, added.Body,
                        added.EncryptionLevel, [.. added.MediaIds], added.OccurredAtUtc, e.Version, IsRemoved: false)
                ]
            },
            DatapadFileEdited edited when snapshot is not null => snapshot with
            {
                Files = ReplaceFile(snapshot, edited.FileId, file => file with
                {
                    ParentFolderId = edited.ParentFolderId,
                    Title = edited.Title,
                    NormalizedTitle = edited.NormalizedTitle,
                    Body = edited.Body,
                    EncryptionLevel = edited.EncryptionLevel,
                    MediaIds = [.. edited.MediaIds],
                    Version = e.Version
                })
            },
            DatapadFileRemoved removed when snapshot is not null => snapshot with
            {
                Files = ReplaceFile(snapshot, removed.FileId, file => file with
                {
                    Body = string.Empty,
                    MediaIds = [],
                    IsRemoved = true,
                    Version = e.Version,
                    Removal = Removal(snapshot, DatapadTrees.ToNode(file), removed.Player, removed.OccurredAtUtc, e)
                })
            },
            DatapadFileRestored restored when snapshot is not null => snapshot with
            {
                Files = ReplaceFile(snapshot, restored.FileId, file => file with
                {
                    ParentFolderId = restored.ParentFolderId,
                    Title = restored.Title,
                    NormalizedTitle = restored.NormalizedTitle,
                    Body = restored.Body,
                    EncryptionLevel = restored.EncryptionLevel,
                    MediaIds = [.. restored.MediaIds],
                    Version = e.Version,
                    IsRemoved = false,
                    Removal = null
                })
            },
            DatapadItemEncrypted encrypted when snapshot is not null => WithLevel(snapshot, encrypted, e.Version),
            _ => snapshot
        };

    private static DatapadDocument WithLevel(DatapadDocument datapad, DatapadItemEncrypted encrypted, long version) =>
        encrypted.Target switch
        {
            HackingTarget.Datapad => datapad with { HackingDifficulty = encrypted.Level, DetailsVersion = version },
            HackingTarget.DatapadFolder => datapad with
            {
                Folders = ReplaceFolder(datapad, encrypted.ItemId,
                    folder => folder with { EncryptionLevel = encrypted.Level, Version = version })
            },
            HackingTarget.DatapadFile => datapad with
            {
                Files = ReplaceFile(datapad, encrypted.ItemId,
                    file => file with { EncryptionLevel = encrypted.Level, Version = version })
            },
            _ => throw new InvalidOperationException($"{encrypted.Target} is not part of a datapad.")
        };

    private static StoredDatapadRemoval Removal(DatapadDocument before, ContentNode node, DatapadPlayer? player,
        DateTimeOffset removedAtUtc, IEvent e) =>
        new(removedAtUtc, player?.CharacterId, player is null ? e.UserName : null, DatapadTrees.EffectiveLevel(before, node));

    private static StoredDatapadFolder[] ReplaceFolder(DatapadDocument datapad, Guid folderId,
        Func<StoredDatapadFolder, StoredDatapadFolder> change) =>
        [.. datapad.Folders.Select(folder => folder.Id == folderId ? change(folder) : folder)];

    private static StoredDatapadFile[] ReplaceFile(DatapadDocument datapad, Guid fileId,
        Func<StoredDatapadFile, StoredDatapadFile> change) =>
        [.. datapad.Files.Select(file => file.Id == fileId ? change(file) : file)];

    private static DatapadDocument WithDerivedValues(DatapadDocument datapad)
    {
        StoredDatapadFolder[] folders = [.. datapad.Folders.Where(folder => !folder.IsRemoved)];
        StoredDatapadFile[] files = [.. datapad.Files.Where(file => !file.IsRemoved)];
        string[] texts =
        [
            datapad.Name,
            datapad.Description ?? string.Empty,
            .. folders.Select(folder => folder.Name),
            .. files.SelectMany(file => new[] { file.Title, file.Body })
        ];
        return datapad with
        {
            MediaIds = [.. files.SelectMany(file => file.MediaIds).Distinct()],
            SearchText = CatalogNames.Normalize(string.Join('\n', texts))
        };
    }
}
