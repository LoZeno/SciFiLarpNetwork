using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.ContentBodies;
using SciFiLarpNetwork.Backend.Api.Encryption;
using SciFiLarpNetwork.Backend.Api.Media;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.ContentMarkdown.Blocks;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <summary>Builds the Siren representations of the signed-in character's Storage (WEBFORM-08).</summary>
internal sealed class StorageResources(IApplicationText text, string pathBase)
{
    private const string JsonType = "application/json";

    private const string StorageRoute = "/api/v1/device/storage";

    public static CharacterFeature Feature { get; } = new(SirenRelations.Storage, StorageRoute, "storage.title");

    private readonly EncryptionActions _encryption = new(text);

    private string StoragePath => $"{pathBase}{StorageRoute}";

    public string FolderPath(Guid folderId) => $"{StoragePath}/folders/{folderId:D}";

    public string FilePath(Guid fileId) => $"{StoragePath}/files/{fileId:D}";

    public SirenEntity<StorageProperties> Storage(StorageDetails storage) =>
        new()
        {
            Class = ["storage"],
            Properties = new StorageProperties(storage.StorageId, storage.ProtectionLevel, ContentTree.MaximumNameLength,
                StorageRules.MaximumBodyLength, ContentTree.MaximumNodes),
            Entities =
            [
                .. storage.Folders.Select(FolderEntity),
                .. storage.Files.Select(file => new SirenSubEntity
                {
                    Rel = [SirenRelations.StorageFile],
                    Class = ["storage-file"],
                    Href = FilePath(file.FileId),
                    Properties = SirenJson.ToElement(file)
                })
            ],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = StoragePath },
                new SirenLink { Rel = [SirenRelations.CharacterSession], Href = $"{pathBase}/api/v1/device/character-session" },
                MediaContentLink()
            ],
            Actions =
            [
                AddFolderAction(),
                AddFileAction(),
                .. _encryption.For("storage", StoragePath),
                PreviewAction(),
                CloseAction()
            ]
        };

    public SirenEntity<StorageFileProperties> File(StorageFileDetails details)
    {
        var file = details.File;
        return new SirenEntity<StorageFileProperties>
        {
            Class = ["storage-file"],
            Properties = new StorageFileProperties(file.FileId, file.ParentFolderId, file.Title, file.EncryptionLevel,
                file.CreatedAtUtc, file.ChangedAtUtc, file.Version, details.Body, ContentBlockProperties.From(details.BodyBlocks)),
            Links = [new SirenLink { Rel = ["self"], Href = FilePath(file.FileId) }, StorageLink(), MediaContentLink()],
            Actions = FileActions(file.FileId)
        };
    }

    /// <param name="isFolder">Whether the item is a folder; otherwise it is a file.</param>
    public SirenEntity<SavedStorageItemProperties> Saved(SavedStorageItem saved, bool isFolder) =>
        new()
        {
            Class = ["saved-storage-item"],
            Properties = new SavedStorageItemProperties(saved.ItemId, saved.Version),
            Links = [new SirenLink { Rel = ["item"], Href = ItemPath(saved.ItemId, isFolder) }, StorageLink()],
            Actions = ItemActions(saved.ItemId, isFolder)
        };

    /// <summary>The Storage itself was encrypted.</summary>
    public SirenEntity<SavedStorageItemProperties> Encrypted(SavedStorageItem storage) =>
        new()
        {
            Class = ["saved-storage-item"],
            Properties = new SavedStorageItemProperties(storage.ItemId, storage.Version),
            Links = [StorageLink()]
        };

    public SirenEntity<SavedStorageItemProperties> Removed(SavedStorageItem removed) =>
        new()
        {
            Class = ["removed-storage-item"],
            Properties = new SavedStorageItemProperties(removed.ItemId, removed.Version),
            Links = [StorageLink()]
        };

    /// <param name="action">What the closed request was for; an item it removed can no longer be changed.</param>
    public SirenEntity<ClosedStorageRequestProperties> Closed(StorageAction action, ClosedStorageRequest request)
    {
        var isFolder = action is StorageAction.AddFolder or StorageAction.RenameFolder or StorageAction.MoveFolder
            or StorageAction.RemoveFolder or StorageAction.EncryptFolder;
        var hasItem = action is not (StorageAction.RemoveFolder or StorageAction.RemoveFile or StorageAction.EncryptStorage);
        return new SirenEntity<ClosedStorageRequestProperties>
        {
            Class = ["closed-request"],
            Properties = new ClosedStorageRequestProperties(
                request.First is not null, request.First?.ItemId, request.First?.Version),
            Links = [StorageLink()],
            Actions = request.First is { } first && hasItem ? ItemActions(first.ItemId, isFolder) : []
        };
    }

    public SirenEntity<ContentPreviewProperties> Preview(IReadOnlyList<ContentBlock> blocks) =>
        new()
        {
            Class = ["content-preview"],
            Properties = new ContentPreviewProperties(ContentBlockProperties.From(blocks)),
            Links = [StorageLink(), MediaContentLink()]
        };

    private SirenSubEntity FolderEntity(StorageFolderSummary folder) =>
        new()
        {
            Rel = [SirenRelations.StorageFolder],
            Class = ["storage-folder"],
            Properties = SirenJson.ToElement(folder),
            Actions = FolderActions(folder.FolderId)
        };

    private string ItemPath(Guid itemId, bool isFolder) => isFolder ? FolderPath(itemId) : FilePath(itemId);

    private SirenAction[] ItemActions(Guid itemId, bool isFolder) =>
        isFolder ? FolderActions(itemId) : FileActions(itemId);

    private SirenAction[] FolderActions(Guid folderId) =>
    [
        new SirenAction
        {
            Name = "rename-folder",
            Href = FolderPath(folderId),
            Method = "PUT",
            Type = JsonType,
            Title = text.GetLocalizedText("storage.renameFolder"),
            Fields = [RequestIdField(), VersionField(), NameField()]
        },
        MoveAction("move-folder", FolderPath(folderId), "storage.moveFolder"),
        RequestMoveEncryptionAction(FolderPath(folderId)),
        RemoveAction("remove-folder", FolderPath(folderId), "storage.removeFolder"),
        .. _encryption.For("folder", FolderPath(folderId))
    ];

    private SirenAction[] FileActions(Guid fileId) =>
    [
        new SirenAction
        {
            Name = "edit-file",
            Href = FilePath(fileId),
            Method = "PUT",
            Type = JsonType,
            Title = text.GetLocalizedText("storage.editFile"),
            Fields = [RequestIdField(), VersionField(), .. FileFields()]
        },
        MoveAction("move-file", FilePath(fileId), "storage.moveFile"),
        RequestMoveEncryptionAction(FilePath(fileId)),
        RemoveAction("remove-file", FilePath(fileId), "storage.removeFile"),
        .. _encryption.For("file", FilePath(fileId))
    ];

    private SirenLink StorageLink() => new() { Rel = [SirenRelations.Storage], Href = StoragePath };

    private SirenLink MediaContentLink() => PlayerMediaLinks.Content(pathBase);

    private SirenAction AddFolderAction() =>
        new()
        {
            Name = "add-folder",
            Href = $"{StoragePath}/folders",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("storage.addFolder"),
            Fields = [RequestIdField(), ParentField(), NameField()]
        };

    private SirenAction AddFileAction() =>
        new()
        {
            Name = "add-file",
            Href = $"{StoragePath}/files",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("storage.addFile"),
            Fields = [RequestIdField(), ParentField(), .. FileFields()]
        };

    private SirenAction MoveAction(string name, string href, string titleKey) =>
        new()
        {
            Name = name,
            Href = $"{href}/move",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText(titleKey),
            Fields =
            [
                RequestIdField(), VersionField(), ParentField(), .. LevelFields(),
                new SirenField { Name = "encryptionRequestId", Type = "hidden" }
            ]
        };

    /// <summary>Asks for the encryption that a move into an encrypted folder needs.</summary>
    private SirenAction RequestMoveEncryptionAction(string href) =>
        new()
        {
            Name = "request-move-encryption",
            Href = $"{href}/move/encryption-requests",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("encryption.encrypt"),
            Fields = [ParentField()]
        };

    private SirenAction RemoveAction(string name, string href, string titleKey) =>
        new()
        {
            Name = name,
            Href = href,
            Method = "DELETE",
            Type = JsonType,
            Title = text.GetLocalizedText(titleKey),
            Fields = [RequestIdField(), VersionField()]
        };

    private SirenAction PreviewAction() =>
        new()
        {
            Name = "preview-body",
            Href = $"{StoragePath}/body-preview",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("contentEditor.preview"),
            Fields =
            [
                new SirenField { Name = "fileId", Type = "hidden" },
                new SirenField { Name = "body", Type = "text", Title = text.GetLocalizedText("storage.body") }
            ]
        };

    private SirenAction CloseAction() =>
        new()
        {
            Name = "close-request",
            Href = $"{StoragePath}/closed-requests",
            Method = "POST",
            Type = JsonType,
            Title = text.GetLocalizedText("common.close"),
            Fields = [RequestIdField(), new SirenField { Name = "action", Type = "text" }]
        };

    private SirenField NameField() =>
        new() { Name = "name", Type = "text", Title = text.GetLocalizedText("storage.folderName") };

    private SirenField[] FileFields() =>
    [
        new SirenField { Name = "title", Type = "text", Title = text.GetLocalizedText("storage.fileTitle") },
        new SirenField { Name = "body", Type = "text", Title = text.GetLocalizedText("storage.body") }
    ];

    private static SirenField ParentField() => new() { Name = "parentFolderId", Type = "hidden" };

    private static SirenField[] LevelFields() =>
    [
        new SirenField { Name = "levelBefore", Type = "hidden" },
        new SirenField { Name = "levelAfter", Type = "hidden" }
    ];

    private static SirenField RequestIdField() => new() { Name = "requestId", Type = "hidden" };

    private static SirenField VersionField() => new() { Name = "version", Type = "hidden" };
}
