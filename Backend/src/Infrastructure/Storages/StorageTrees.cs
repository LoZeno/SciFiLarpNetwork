using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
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

    public static StorageDetails ToDetails(StorageDocument storage) =>
        new(
            storage.StorageId,
            [.. storage.Folders.Select(ToSummary)],
            [.. storage.Files.Select(ToSummary)]);

    public static StorageFileSummary ToSummary(StoredStorageFile file) =>
        new(file.Id, file.ParentFolderId, file.Title, file.EncryptionLevel, file.CreatedAtUtc, file.ChangedAtUtc, file.Version);

    private static StorageFolderSummary ToSummary(StoredStorageFolder folder) =>
        new(folder.Id, folder.ParentFolderId, folder.Name, folder.EncryptionLevel, folder.CreatedAtUtc, folder.ChangedAtUtc, folder.Version);

    private static ContentNode ToNode(StoredStorageFolder folder) =>
        new(folder.Id, ContentNodeKind.Folder, folder.ParentFolderId, folder.NormalizedName, folder.EncryptionLevel);

    private static ContentNode ToNode(StoredStorageFile file) =>
        new(file.Id, ContentNodeKind.File, file.ParentFolderId, file.NormalizedTitle, file.EncryptionLevel);
}
