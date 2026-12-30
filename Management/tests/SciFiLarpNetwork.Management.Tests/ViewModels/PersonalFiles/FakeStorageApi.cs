using System.Net;
using System.Text.Json;
using NSubstitute;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Tests.TestDoubles;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.PersonalFiles;

/// <summary>
/// The character search and the characters' Storages as the backend lists them (SPEC-39), with the same Siren shape,
/// links and <c>set-storage-level</c> action, served through a substitute API client. The first character, Kira, holds the
/// Storages added with <see cref="AddStorage"/>.
/// </summary>
internal sealed class FakeStorageApi
{
    public const string CharactersHref = "/api/v1/characters";
    private const int PageSize = 50;
    public const string KiraHref = "/api/v1/characters/00000000-0000-0000-0000-00000000000a";
    public const string StoragesHref = KiraHref + "/storages";
    private static readonly Guid KiraId = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly List<FakeStorageCharacter> _characters = [new(KiraId, 1, "Kira")];
    private readonly List<FakeStorage> _storages = [];
    private readonly Dictionary<string, TaskCompletionSource> _held = [];

    public FakeStorageApi()
    {
        Client.SubmitActionAsync(default!, default!, default, default!, default)
            .ReturnsForAnyArgs(call => SetLevel(call.ArgAt<SirenAction>(1).Href, call.ArgAt<JsonElement?>(2)!.Value));
        Client.GetResourceAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs(call => Get(call.ArgAt<string>(1)));
        Client.GetImageAsync(default!, default!, default!, default)
            .ReturnsForAnyArgs([1, 2, 3]);
        Client.DiscoverAsync(default!, default!, default)
            .ReturnsForAnyArgs(new ApiDiscovery(
                new SirenEntity { Class = ["api"], Properties = Json(new { title = "Administration" }) },
                [new SirenLink { Rel = [SirenRelations.Navigation, SirenRelations.PersonalFiles], Href = CharactersHref, Title = "Personal files" }]));
    }

    public IManagementApiClient Client { get; } = ManagementApiSubstitute.Create();

    /// <summary>Every href read, in order.</summary>
    public List<string> Gets { get; } = [];

    /// <summary>Failures for every read of the given href.</summary>
    public Dictionary<string, Exception> GetFailures { get; } = [];

    /// <summary>Whether the signed-in account is an administrator, who may set levels.</summary>
    public bool IsAdministrator { get; set; } = true;

    /// <summary>The bodies of the levels sent, in order.</summary>
    public List<string> LevelsSent { get; } = [];

    /// <summary>The searches sent, as typed.</summary>
    public List<string> Searches { get; } = [];

    /// <summary>Whether each search sent asked for archived characters too.</summary>
    public List<bool> ArchivedSearches { get; } = [];

    public FakeStorageCharacter Kira => _characters[0];

    public FakeStorageCharacter AddCharacter(string name, bool isArchived = false)
    {
        var character = new FakeStorageCharacter(Guid.NewGuid(), _characters.Count + 1, name, isArchived);
        _characters.Add(character);
        return character;
    }

    public void RemoveCharacter(FakeStorageCharacter character) => _characters.Remove(character);

    /// <param name="storageId">The Storage's identifier; <see langword="null"/> while nobody has used it.</param>
    public FakeStorage AddStorage(string networkName, bool isOpen = true, Guid? storageId = null, FakeStorageCharacter? owner = null)
    {
        var storage = new FakeStorage((owner ?? Kira).Id, Guid.NewGuid(), networkName, networkName.ToLowerInvariant(), isOpen,
            storageId);
        _storages.Add(storage);
        return storage;
    }

    /// <summary>Holds the next answer for <paramref name="href"/> until the returned source is completed.</summary>
    public TaskCompletionSource Hold(string href)
    {
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _held[href] = gate;
        return gate;
    }

    public static string CharacterHref(Guid characterId) => $"{CharactersHref}/{characterId:D}";

    public static string StoragesOf(Guid characterId) => $"{CharacterHref(characterId)}/storages";

    public static string StorageHref(FakeStorage storage) => $"{StoragesOf(storage.CharacterId)}/{storage.NetworkId:D}";

    public static string FileHref(FakeStorage storage, FakeStorageFile file) => $"{StorageHref(storage)}/files/{file.Id:D}";

    private Task<SirenEntity> SetLevel(string href, JsonElement body)
    {
        LevelsSent.Add(body.GetRawText());
        var storage = _storages.Single(storage => href == $"{StorageHref(storage)}/level");
        if (body.GetProperty("levelVersion").GetInt64() != storage.LevelVersion)
        {
            return Task.FromException<SirenEntity>(new ManagementApiException("errors.staleVersion", HttpStatusCode.Conflict));
        }

        storage.SetLevel(body.GetProperty("protectionLevel").GetInt32());
        return Task.FromResult(StorageEntity(storage));
    }

    private Task<SirenEntity> Get(string href) =>
        _held.Remove(href, out var gate) ? AfterAsync(gate.Task, href) : Answer(href);

    private async Task<SirenEntity> AfterAsync(Task gate, string href)
    {
        await gate;
        return await Answer(href);
    }

    private Task<SirenEntity> Answer(string href)
    {
        Gets.Add(href);
        if (GetFailures.TryGetValue(href, out var failure))
        {
            return Task.FromException<SirenEntity>(failure);
        }

        if (href == CharactersHref)
        {
            return Task.FromResult(CharacterCollection([]));
        }

        if (href.StartsWith($"{CharactersHref}?", StringComparison.Ordinal))
        {
            var query = href[(CharactersHref.Length + 1)..].Split('&').Select(pair => pair.Split('='))
                .ToDictionary(pair => pair[0], pair => Uri.UnescapeDataString(pair[1]));
            var search = query.GetValueOrDefault("search", string.Empty);
            var includeArchived = query.GetValueOrDefault("includeArchived") == "true";
            Searches.Add(search);
            ArchivedSearches.Add(includeArchived);
            var found = _characters.Where(character =>
                character.Name.Contains(search, StringComparison.OrdinalIgnoreCase) && (includeArchived || !character.IsArchived)).ToArray();
            return Task.FromResult(CharacterCollection(found.Take(PageSize),
                found.Length > PageSize ? $"{href}&page=2" : null));
        }

        foreach (var character in _characters)
        {
            if (href == CharacterHref(character.Id))
            {
                return Task.FromResult(CharacterEntity(character));
            }

            if (href == StoragesOf(character.Id))
            {
                return Task.FromResult(Collection(character));
            }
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

    private static SirenEntity CharacterCollection(IEnumerable<FakeStorageCharacter> characters, string? nextHref = null) =>
        new()
        {
            Links = nextHref is null ? [] : [new SirenLink { Rel = [SirenRelations.Next], Href = nextHref }],
            Class = ["character-collection"],
            Properties = Json(new { title = "Characters" }),
            Entities = [.. characters.Select(character => new SirenSubEntity
            {
                Rel = ["item"],
                Class = ["character"],
                Href = CharacterHref(character.Id),
                Properties = Json(CharacterProperties(character))
            })],
            Actions =
            [
                new SirenAction
                {
                    Name = "search-characters",
                    Href = CharactersHref,
                    Method = "GET",
                    Fields =
                    [
                        new SirenField { Name = "search", Type = "text" },
                        new SirenField { Name = "includeArchived", Type = "checkbox" }
                    ]
                }
            ]
        };

    private static SirenEntity CharacterEntity(FakeStorageCharacter character) =>
        new()
        {
            Class = ["character"],
            Properties = Json(CharacterProperties(character)),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = CharacterHref(character.Id) },
                new SirenLink { Rel = [SirenRelations.CharacterStorages], Href = StoragesOf(character.Id) }
            ]
        };

    private static object CharacterProperties(FakeStorageCharacter character) =>
        new
        {
            characterId = character.Id,
            number = character.Number,
            playerId = Guid.Empty,
            playerDisplayName = "Ann",
            name = character.Name,
            experiencePoints = 0,
            status = "active",
            qrIdentifier = "qr",
            stats = Array.Empty<object>(),
            kind = "pc",
            hasDefaultNetwork = true,
            networkIds = Array.Empty<Guid>(),
            inboxes = Array.Empty<object>(),
            isArchived = character.IsArchived,
            version = 1
        };

    private SirenEntity Collection(FakeStorageCharacter character) =>
        new()
        {
            Class = ["character-storage-collection"],
            Properties = Json(new { characterId = character.Id, count = _storages.Count(storage => storage.CharacterId == character.Id) }),
            Entities =
            [
                .. _storages.Where(storage => storage.CharacterId == character.Id).Select(storage => new SirenSubEntity
                {
                    Rel = [SirenRelations.CharacterStorage],
                    Class = ["character-storage"],
                    Href = StorageHref(storage),
                    Properties = Json(Summary(storage))
                })
            ],
            Links = [new SirenLink { Rel = ["self"], Href = StoragesOf(character.Id) }]
        };

    private SirenEntity StorageEntity(FakeStorage storage) =>
        new()
        {
            Class = ["character-storage"],
            Properties = Json(new
            {
                characterId = Guid.Empty,
                storage = Summary(storage),
                protectionLevel = storage.Level,
                levelVersion = storage.LevelVersion,
                folders = storage.Folders.Select(folder => new
                {
                    folderId = folder.Id,
                    parentFolderId = folder.ParentFolderId,
                    name = folder.Name,
                    encryptionLevel = folder.EncryptionLevel,
                    inheritedLevel = folder.InheritedLevel,
                    isGate = folder.EncryptionLevel > folder.InheritedLevel,
                    createdAtUtc = folder.CreatedAtUtc,
                    changedAtUtc = folder.ChangedAtUtc,
                    encryptions = folder.Encryptions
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
            Links = [new SirenLink { Rel = ["self"], Href = StorageHref(storage) }],
            Actions = IsAdministrator
                ? [new SirenAction { Name = "set-storage-level", Href = $"{StorageHref(storage)}/level", Method = "PUT" }]
                : []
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
        new
        {
            networkId = storage.NetworkId,
            networkName = storage.NetworkName,
            networkCode = storage.NetworkCode,
            isOpen = storage.IsOpen,
            storageId = storage.StorageId
        };

    private static object FileSummary(FakeStorageFile file) =>
        new
        {
            fileId = file.Id,
            parentFolderId = file.ParentFolderId,
            title = file.Title,
            encryptionLevel = file.EncryptionLevel,
            inheritedLevel = file.InheritedLevel,
            isGate = file.EncryptionLevel > file.InheritedLevel,
            createdAtUtc = file.CreatedAtUtc,
            changedAtUtc = file.ChangedAtUtc,
            encryptions = file.Encryptions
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

internal sealed record FakeStorageCharacter(Guid Id, int Number, string Name, bool IsArchived = false);

internal sealed record FakeStorage(Guid CharacterId, Guid NetworkId, string NetworkName, string NetworkCode, bool IsOpen,
    Guid? StorageId)
{
    public Guid? StorageId { get; private set; } = StorageId;

    public int Level { get; private set; }

    public long LevelVersion { get; private set; } = 1;

    /// <summary>Gives the Storage a level, and its identifier when nobody has used it.</summary>
    public void SetLevel(int level)
    {
        StorageId ??= Guid.NewGuid();
        Level = level;
        LevelVersion++;
    }

    public List<FakeStorageFolder> Folders { get; } = [];

    public List<FakeStorageFile> Files { get; } = [];

    public FakeStorageFolder AddFolder(string name, FakeStorageFolder? parent = null, int encryptionLevel = 0,
        int inheritedLevel = 0, DateTimeOffset? createdAtUtc = null, DateTimeOffset? changedAtUtc = null)
    {
        var created = createdAtUtc ?? DateTimeOffset.UnixEpoch.AddMinutes(Folders.Count + Files.Count);
        var folder = new FakeStorageFolder(Guid.NewGuid(), parent?.Id, name, encryptionLevel, inheritedLevel, created,
            changedAtUtc ?? created);
        Folders.Add(folder);
        return folder;
    }

    public FakeStorageFile AddFile(string title, FakeStorageFolder? parent = null, string body = "Run.", int encryptionLevel = 0,
        int inheritedLevel = 0, DateTimeOffset? createdAtUtc = null, DateTimeOffset? changedAtUtc = null,
        params Guid[] mediaIds)
    {
        var created = createdAtUtc ?? DateTimeOffset.UnixEpoch.AddMinutes(Folders.Count + Files.Count);
        var file = new FakeStorageFile(Guid.NewGuid(), parent?.Id, title, body, encryptionLevel, inheritedLevel, created,
            changedAtUtc ?? created, mediaIds);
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
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ChangedAtUtc)
{
    /// <summary>Newest first, as the backend answers them.</summary>
    public List<FakeStorageEncryption> Encryptions { get; } = [];
}

internal sealed record FakeStorageFile(
    Guid Id,
    Guid? ParentFolderId,
    string Title,
    string Body,
    int EncryptionLevel,
    int InheritedLevel,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ChangedAtUtc,
    Guid[] MediaIds)
{
    /// <summary>Newest first, as the backend answers them.</summary>
    public List<FakeStorageEncryption> Encryptions { get; } = [];
}

/// <summary>One encryption; a helper who is not a known character has no number and no name.</summary>
internal sealed record FakeStorageEncryption(int? HelperNumber, string? HelperName, int Level, DateTimeOffset EncryptedAtUtc)
{
    public Guid HelperCharacterId { get; } = Guid.NewGuid();
}
