using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

/// <summary>Reads a Storage document as a content tree, and as the details the API shows.</summary>
internal static class StorageTrees
{
    /// <summary>The current folders and files, as the tree rules see them.</summary>
    public static IReadOnlyList<ContentNode> CurrentNodes(StorageDocument? storage) =>
        storage is null
            ? []
            :
            [
                .. storage.Folders.Select(ToNode),
                .. storage.Files.Select(ToNode)
            ];

    public static StoredStorageFolder? CurrentFolder(StorageDocument? storage, Guid folderId) =>
        storage?.Folders.FirstOrDefault(folder => folder.Id == folderId);

    public static StoredStorageFile? CurrentFile(StorageDocument? storage, Guid fileId) =>
        storage?.Files.FirstOrDefault(file => file.Id == fileId);

    /// <returns>
    /// The version of the current folder or file, or of the level of the Storage itself; <see langword="null"/> when the
    /// Storage has no such item.
    /// </returns>
    public static long? VersionOf(StorageDocument? storage, EncryptedItemKind itemKind, Guid itemId) =>
        itemKind switch
        {
            EncryptedItemKind.Folder => CurrentFolder(storage, itemId)?.Version,
            EncryptedItemKind.File => CurrentFile(storage, itemId)?.Version,
            EncryptedItemKind.Storage => storage?.StorageId == itemId ? storage.LevelVersion : null,
            _ => throw new ArgumentOutOfRangeException(nameof(itemKind), itemKind, "Not kept in a Storage.")
        };

    /// <summary>
    /// The effective level of every current folder and file: the highest level on its path, the Storage's own included.
    /// </summary>
    public static IReadOnlyDictionary<Guid, int> EffectiveLevels(StorageDocument? storage) =>
        EffectiveLevels(CurrentNodes(storage), storage?.ProtectionLevel ?? 0);

    /// <summary>The highest level among each folder or file and the folders around it, without the Storage's own.</summary>
    public static IReadOnlyDictionary<Guid, int> LevelsWithinStorage(StorageDocument? storage) =>
        EffectiveLevels(CurrentNodes(storage), rootLevel: 0);

    /// <summary>The effective level of the current folder or file once <paramref name="change"/> is made to it.</summary>
    public static int EffectiveLevelWith(StorageDocument storage, Guid itemId, Func<ContentNode, ContentNode> change) =>
        EffectiveLevels([.. CurrentNodes(storage).Select(node => node.Id == itemId ? change(node) : node)],
            storage.ProtectionLevel)[itemId];

    /// <summary>What a new level does to the current folder or file, or to the Storage itself.</summary>
    public static EncryptionComparison CompareEncryption(StorageDocument storage, Guid itemId, long itemVersion, int level) =>
        itemId == storage.StorageId
            ? new EncryptionComparison(itemVersion, storage.ProtectionLevel, level)
            : new EncryptionComparison(itemVersion, EffectiveLevels(storage)[itemId],
                EffectiveLevelWith(storage, itemId, node => node with { Level = level }));

    public static StorageDetails ToDetails(StorageDocument storage) =>
        new(
            storage.StorageId,
            storage.ProtectionLevel,
            [.. storage.Folders.Select(ToSummary)],
            [.. storage.Files.Select(ToSummary)]);

    public static StorageFileSummary ToSummary(StoredStorageFile file) =>
        new(file.Id, file.ParentFolderId, file.Title, file.EncryptionLevel, file.CreatedAtUtc, file.ChangedAtUtc, file.Version);

    private static StorageFolderSummary ToSummary(StoredStorageFolder folder) =>
        new(folder.Id, folder.ParentFolderId, folder.Name, folder.EncryptionLevel, folder.CreatedAtUtc, folder.ChangedAtUtc, folder.Version);

    private static Dictionary<Guid, int> EffectiveLevels(IReadOnlyCollection<ContentNode> nodes, int rootLevel)
    {
        var gates = ContentTree.Gates(nodes, rootLevel);
        return nodes.ToDictionary(node => node.Id, node => gates.TryGetValue(node.Id, out var gate)
            ? Math.Max(gate.InheritedLevel, node.Level)
            : node.Level);
    }

    private static ContentNode ToNode(StoredStorageFolder folder) =>
        new(folder.Id, ContentNodeKind.Folder, folder.ParentFolderId, folder.NormalizedName, folder.EncryptionLevel);

    private static ContentNode ToNode(StoredStorageFile file) =>
        new(file.Id, ContentNodeKind.File, file.ParentFolderId, file.NormalizedTitle, file.EncryptionLevel);
}
