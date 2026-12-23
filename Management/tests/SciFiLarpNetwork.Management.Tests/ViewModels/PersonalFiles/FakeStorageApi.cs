using System.Net;
using System.Text.Json;
using NSubstitute;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Tests.TestDoubles;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.PersonalFiles;

/// <summary>
/// A character's Storages as the backend lists them (SPEC-39): read-only resources, with the same Siren shape and
/// links, served through a substitute API client.
/// </summary>
internal sealed class FakeStorageApi
{
    public const string StoragesHref = "/api/v1/characters/00000000-0000-0000-0000-00000000000a/storages";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly List<FakeStorage> _storages = [];

    public FakeStorageApi()
    {
        Client.GetResourceAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(call => Get(call.ArgAt<string>(1)));
        Client.GetImageAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs([1, 2, 3]);
    }

    public IManagementApiClient Client { get; } = ManagementApiSubstitute.Create();

    /// <summary>Every href read, in order.</summary>
    public List<string> Gets { get; } = [];

    /// <summary>Failures for every read of the given href.</summary>
    public Dictionary<string, Exception> GetFailures { get; } = [];

    public FakeStorage AddStorage(string networkName, bool isOpen = true)
    {
        var storage = new FakeStorage(Guid.NewGuid(), networkName, networkName.ToLowerInvariant(), isOpen);
        _storages.Add(storage);
        return storage;
    }

    public static string StorageHref(FakeStorage storage) => $"{StoragesHref}/{storage.NetworkId:D}";

    public static string FileHref(FakeStorage storage, FakeStorageFile file) => $"{StorageHref(storage)}/files/{file.Id:D}";

    private Task<SirenEntity> Get(string href)
    {
        Gets.Add(href);
        if (GetFailures.TryGetValue(href, out var failure))
        {
            return Task.FromException<SirenEntity>(failure);
        }

        if (href == StoragesHref)
        {
            return Task.FromResult(Collection());
        }

        foreach (var storage in _storages)
        {
            if (href == StorageHref(storage))
            {
                return Task.FromResult(StorageEntity(storage));
            }

            if (storage.Files.FirstOrDefault(file => href == FileHref(storage, file)) is { } file)
            {
                return Task.FromResult(FileEntity(storage, file));
            }
        }

        return Task.FromException<SirenEntity>(new ManagementApiException("errors.notFound", HttpStatusCode.NotFound));
    }

    private SirenEntity Collection() =>
        new()
        {
            Class = ["character-storage-collection"],
            Properties = Json(new { characterId = Guid.Empty, count = _storages.Count }),
            Entities =
            [
                .. _storages.Select(storage => new SirenSubEntity
                {
                    Rel = [SirenRelations.CharacterStorage],
                    Class = ["character-storage"],
                    Href = StorageHref(storage),
                    Properties = Json(Summary(storage))
                })
            ],
            Links = [new SirenLink { Rel = ["self"], Href = StoragesHref }]
        };

    private static SirenEntity StorageEntity(FakeStorage storage) =>
        new()
        {
            Class = ["character-storage"],
            Properties = Json(new
            {
                characterId = Guid.Empty,
                storage = Summary(storage),
                folders = storage.Folders.Select(folder => new
                {
                    folderId = folder.Id,
                    parentFolderId = folder.ParentFolderId,
                    name = folder.Name,
                    encryptionLevel = folder.EncryptionLevel,
                    inheritedLevel = folder.InheritedLevel,
                    isGate = folder.EncryptionLevel > folder.InheritedLevel,
                    createdAtUtc = folder.CreatedAtUtc
                }),
                files = storage.Files.Select(FileSummary)
            }),
            Entities =
            [
                .. storage.Files.Select(file => new SirenSubEntity
                {
                    Rel = [SirenRelations.CharacterStorageFile],
                    Class = ["character-storage-file"],
                    Href = FileHref(storage, file),
                    Properties = Json(FileSummary(file))
                })
            ],
            Links = [new SirenLink { Rel = ["self"], Href = StorageHref(storage) }]
        };

    private static SirenEntity FileEntity(FakeStorage storage, FakeStorageFile file) =>
        new()
        {
            Class = ["character-storage-file"],
            Properties = Json(new
            {
                characterId = Guid.Empty,
                networkId = storage.NetworkId,
                file = FileSummary(file),
                body = file.Body,
                media = file.MediaIds.Select(MediaProperties)
            }),
            Entities =
            [
                .. file.MediaIds.Select(mediaId => new SirenSubEntity
                {
                    Rel = ["item"],
                    Class = ["media"],
                    Properties = Json(MediaProperties(mediaId)),
                    Links =
                    [
                        new SirenLink
                        {
                            Rel = [SirenRelations.MediaContent], Href = $"/api/v1/media/{mediaId:D}/content", Type = "image/png"
                        }
                    ]
                })
            ],
            Links = [new SirenLink { Rel = ["self"], Href = FileHref(storage, file) }]
        };

    private static object Summary(FakeStorage storage) =>
        new { networkId = storage.NetworkId, networkName = storage.NetworkName, networkCode = storage.NetworkCode, isOpen = storage.IsOpen };

    private static object FileSummary(FakeStorageFile file) =>
        new
        {
            fileId = file.Id,
            parentFolderId = file.ParentFolderId,
            title = file.Title,
            encryptionLevel = file.EncryptionLevel,
            inheritedLevel = file.InheritedLevel,
            isGate = file.EncryptionLevel > file.InheritedLevel,
            createdAtUtc = file.CreatedAtUtc
        };

    private static object MediaProperties(Guid mediaId) =>
        new
        {
            mediaId,
            name = "Dock map",
            origin = "messages",
            mediaType = "image/png",
            kind = "picture",
            byteCount = 3,
            width = 1,
            height = 1,
            uploadedAtUtc = DateTimeOffset.UnixEpoch,
            uploadedBy = "Game master"
        };

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, JsonOptions);
}

internal sealed record FakeStorage(Guid NetworkId, string NetworkName, string NetworkCode, bool IsOpen)
{
    public List<FakeStorageFolder> Folders { get; } = [];

    public List<FakeStorageFile> Files { get; } = [];

    public FakeStorageFolder AddFolder(string name, FakeStorageFolder? parent = null, int encryptionLevel = 0,
        int inheritedLevel = 0, DateTimeOffset? createdAtUtc = null)
    {
        var folder = new FakeStorageFolder(Guid.NewGuid(), parent?.Id, name, encryptionLevel, inheritedLevel,
            createdAtUtc ?? DateTimeOffset.UnixEpoch.AddMinutes(Folders.Count + Files.Count));
        Folders.Add(folder);
        return folder;
    }

    public FakeStorageFile AddFile(string title, FakeStorageFolder? parent = null, string body = "Run.", int encryptionLevel = 0,
        int inheritedLevel = 0, DateTimeOffset? createdAtUtc = null, params Guid[] mediaIds)
    {
        var file = new FakeStorageFile(Guid.NewGuid(), parent?.Id, title, body, encryptionLevel, inheritedLevel,
            createdAtUtc ?? DateTimeOffset.UnixEpoch.AddMinutes(Folders.Count + Files.Count), mediaIds);
        Files.Add(file);
        return file;
    }
}

internal sealed record FakeStorageFolder(
    Guid Id,
    Guid? ParentFolderId,
    string Name,
    int EncryptionLevel,
    int InheritedLevel,
    DateTimeOffset CreatedAtUtc);

internal sealed record FakeStorageFile(
    Guid Id,
    Guid? ParentFolderId,
    string Title,
    string Body,
    int EncryptionLevel,
    int InheritedLevel,
    DateTimeOffset CreatedAtUtc,
    Guid[] MediaIds);
