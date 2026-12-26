using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Infrastructure.Storages.StorageDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

/// <summary>Reads a Storage document as a content tree, and as the details the API shows.</summary>
internal static class StorageTrees
{
    /// <summary>The level the top of a Storage opens at, until Phase G gives accounts a protection level (WEBFORM-13).</summary>
    public const int RootLevel = 0;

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

    /// <returns>The version of the current folder or file, or <see langword="null"/> when there is none.</returns>
    public static long? VersionOf(StorageDocument? storage, EncryptedItemKind itemKind, Guid itemId) =>
        itemKind == EncryptedItemKind.Folder
            ? CurrentFolder(storage, itemId)?.Version
            : CurrentFile(storage, itemId)?.Version;

    /// <summary>The effective level of every current folder and file: the highest level on its path.</summary>
    public static IReadOnlyDictionary<Guid, int> EffectiveLevels(StorageDocument? storage) =>
        EffectiveLevels(CurrentNodes(storage));

    /// <summary>The effective level of the current folder or file once <paramref name="change"/> is made to it.</summary>
    public static int EffectiveLevelWith(StorageDocument storage, Guid itemId, Func<ContentNode, ContentNode> change) =>
        EffectiveLevels([.. CurrentNodes(storage).Select(node => node.Id == itemId ? change(node) : node)])[itemId];

    /// <summary>What a new level does to the current folder or file.</summary>
    public static EncryptionComparison CompareEncryption(StorageDocument storage, Guid itemId, long itemVersion, int level) =>
        new(itemVersion, EffectiveLevels(storage)[itemId],
            EffectiveLevelWith(storage, itemId, node => node with { Level = level }));

    public static StorageDetails ToDetails(StorageDocument storage) =>
        new(
            storage.StorageId,
            [.. storage.Folders.Select(ToSummary)],
            [.. storage.Files.Select(ToSummary)]);

    public static StorageFileSummary ToSummary(StoredStorageFile file) =>
        new(file.Id, file.ParentFolderId, file.Title, file.EncryptionLevel, file.CreatedAtUtc, file.ChangedAtUtc, file.Version);

    private static StorageFolderSummary ToSummary(StoredStorageFolder folder) =>
        new(folder.Id, folder.ParentFolderId, folder.Name, folder.EncryptionLevel, folder.CreatedAtUtc, folder.ChangedAtUtc, folder.Version);

    private static Dictionary<Guid, int> EffectiveLevels(IReadOnlyCollection<ContentNode> nodes)
    {
        var gates = ContentTree.Gates(nodes, RootLevel);
        return nodes.ToDictionary(node => node.Id, node => gates.TryGetValue(node.Id, out var gate)
            ? Math.Max(gate.InheritedLevel, node.Level)
            : node.Level);
    }

    private static ContentNode ToNode(StoredStorageFolder folder) =>
        new(folder.Id, ContentNodeKind.Folder, folder.ParentFolderId, folder.NormalizedName, folder.EncryptionLevel);

    private static ContentNode ToNode(StoredStorageFile file) =>
        new(file.Id, ContentNodeKind.File, file.ParentFolderId, file.NormalizedTitle, file.EncryptionLevel);
}
