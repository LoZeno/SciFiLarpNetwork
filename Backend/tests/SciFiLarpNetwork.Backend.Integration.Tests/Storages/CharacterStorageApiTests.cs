using System.Globalization;
using System.Text.Json;
using System.Net;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.News;
using SciFiLarpNetwork.Backend.Tests.Integration.Players;
using SciFiLarpNetwork.Common.Siren;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Storages;

/// <summary>A character's Storages and personal files, read-only, in the Management API (SPEC-39).</summary>
[Collection("Storages database")]
public sealed class CharacterStorageApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string CharactersPath = "/local/api/v1/characters";

    private readonly StorageTestData data = new(factory);

    private static CancellationToken Token => StorageTestData.Token;

    public static TheoryData<string> Roles => ["administrator", "reader"];

    public static TheoryData<string> EveryPath =>
    [
        $"/{Guid.Empty:D}/storages",
        $"/{Guid.Empty:D}/storages/{Guid.Empty:D}",
        $"/{Guid.Empty:D}/storages/{Guid.Empty:D}/files/{Guid.Empty:D}"
    ];

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CharacterLinksToItsStorages()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();

        var character = await GetAsync(client, token, CharacterPath(owner.CharacterId));

        Assert.Equal(StoragesPath(owner.CharacterId), character.LinkHref(SirenRelations.CharacterStorages));
    }

    [Theory]
    [MemberData(nameof(Roles))]
    public async Task ReadersAndAdministratorsListTheStorages(string role)
    {
        using var client = CreateClient(factory);
        var token = await TokenAsync(client, role);
        var (character, _) = await CharacterWithGroupAsync();

        var storages = await GetAsync(client, token, StoragesPath(character.CharacterId));

        Assert.Equal([("core", true), ("crew", true), ("dock", true)], Storages(storages));
    }

    [Fact]
    public async Task LostNetworkWithFilesIsListedAsClosed()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var (character, group) = await CharacterWithGroupAsync();
        await data.FileAsync(StorageTestData.On(character, group));
        await SetGroupAsync(character, group, has: false);

        var storages = await GetAsync(client, token, StoragesPath(character.CharacterId));

        Assert.Equal([("core", true), ("crew", false), ("dock", true)], Storages(storages));
    }

    [Fact]
    public async Task LostNetworkWhoseStorageWasNeverUsedIsNotListed()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var (character, group) = await CharacterWithGroupAsync();
        await SetGroupAsync(character, group, has: false);

        var storages = await GetAsync(client, token, StoragesPath(character.CharacterId));

        Assert.Equal([("core", true), ("dock", true)], Storages(storages));
    }

    [Fact]
    public async Task LostNetworkWhoseStorageWasUsedAndEmptiedIsListedClosed()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var (character, group) = await CharacterWithGroupAsync();
        var crew = StorageTestData.On(character, group);
        var file = await data.FileAsync(crew);
        await data.Commands.RemoveAsync(crew, StorageAction.RemoveFile, Guid.NewGuid(), file.ItemId, file.Version, Token);
        await SetGroupAsync(character, group, has: false);

        var storages = await GetAsync(client, token, StoragesPath(character.CharacterId));

        Assert.Equal([("core", true), ("crew", false), ("dock", true)], Storages(storages));
    }

    [Fact]
    public async Task VersionRootOffersPersonalFilesInTheNavigation()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);

        var root = await GetAsync(client, token, "/local/api/v1");

        Assert.Equal(CharactersPath, NavigationHref(root, SirenRelations.PersonalFiles));
    }

    [Fact]
    public async Task UsedStorageShowsItsIdentifier()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();
        await data.FileAsync(owner);
        var stored = await data.StoredAsync(owner);

        var storages = await GetAsync(client, token, StoragesPath(owner.CharacterId));

        Assert.Equal([stored!.StorageId], StorageIds(storages));
    }

    [Fact]
    public async Task UnusedStorageHasNoIdentifier()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();

        var storages = await GetAsync(client, token, StoragesPath(owner.CharacterId));

        Assert.Equal([null], StorageIds(storages));
    }

    [Fact]
    public async Task OpenedStorageShowsItsIdentifier()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();
        await data.FileAsync(owner);
        var stored = await data.StoredAsync(owner);

        var storage = await GetAsync(client, token, StoragePath(owner));

        Assert.Equal(stored!.StorageId, storage.Property("storage").GetProperty("storageId").GetGuid());
    }

    [Fact]
    public async Task FileShowsWhenItWasLastChanged()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();
        var file = await data.FileAsync(owner, "Memo");
        await data.Commands.EditFileAsync(owner, Guid.NewGuid(), file.ItemId,
            new StorageItemEdit(file.Version, "Memo", "Changed."), Token);
        var stored = await data.StoredAsync(owner);

        var storage = await GetAsync(client, token, StoragePath(owner));

        Assert.Equal(stored!.Files[0].ChangedAtUtc, storage.Property("files")[0].GetProperty("changedAtUtc").GetDateTimeOffset());
    }

    [Fact]
    public async Task FolderShowsWhenItWasLastChanged()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();
        var folder = await data.FolderAsync(owner, "Notes");
        await data.Commands.RenameFolderAsync(owner, Guid.NewGuid(), folder.ItemId,
            new StorageItemEdit(folder.Version, "Logs"), Token);
        var stored = await data.StoredAsync(owner);

        var storage = await GetAsync(client, token, StoragePath(owner));

        Assert.Equal(stored!.Folders[0].ChangedAtUtc, storage.Property("folders")[0].GetProperty("changedAtUtc").GetDateTimeOffset());
    }

    [Theory]
    [InlineData("#{0}@crew")]
    [InlineData(" #{0}@CREW ")]
    [InlineData("{0}")]
    [InlineData("#{0}")]
    public async Task CharacterSearchFindsTheCharacterByStorageLabel(string format)
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var (character, group) = await CharacterWithGroupAsync();
        await data.FileAsync(await data.OwnerAsync("Other"));
        var crew = StorageTestData.On(character, group);
        await data.FileAsync(crew);
        var stored = await data.StoredAsync(crew);

        var found = await GetAsync(client, token, SearchPath(string.Format(CultureInfo.InvariantCulture, format, stored!.StorageId)));

        Assert.Equal([character.CharacterId], FoundIds(found));
    }

    [Fact]
    public async Task CharacterSearchFindsAnArchivedCharacterByStorageLabelWhenAsked()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var (character, group) = await CharacterWithGroupAsync();
        var crew = StorageTestData.On(character, group);
        await data.FileAsync(crew);
        var stored = await data.StoredAsync(crew);
        await ArchiveAsync(character);

        var found = await GetAsync(client, token, $"{SearchPath($"#{stored!.StorageId:D}@crew")}&includeArchived=true");

        Assert.Equal([character.CharacterId], FoundIds(found));
    }

    [Fact]
    public async Task CharacterSearchLeavesAnArchivedCharacterOutByDefault()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var (character, group) = await CharacterWithGroupAsync();
        var crew = StorageTestData.On(character, group);
        await data.FileAsync(crew);
        var stored = await data.StoredAsync(crew);
        await ArchiveAsync(character);

        var found = await GetAsync(client, token, SearchPath($"#{stored!.StorageId:D}@crew"));

        Assert.Empty(FoundIds(found));
    }

    [Fact]
    public async Task LabelWithAnotherNetworkCodeFindsNothing()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();
        await data.FileAsync(owner);
        var stored = await data.StoredAsync(owner);

        var found = await GetAsync(client, token, SearchPath($"#{stored!.StorageId:D}@elsewhere"));

        Assert.Empty(FoundIds(found));
    }

    [Fact]
    public async Task UnknownStorageIdentifierFindsNothing()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        await data.OwnerAsync();

        var found = await GetAsync(client, token, SearchPath(Guid.NewGuid().ToString("D")));

        Assert.Empty(FoundIds(found));
    }

    [Fact]
    public async Task StorageShowsItsFoldersAndFiles()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();
        var folder = await data.FolderAsync(owner);
        await data.FileAsync(owner, "Memo", parentFolderId: folder.ItemId);

        var storage = await GetAsync(client, token, StoragePath(owner));

        Assert.Equal(["Notes", "Memo"], [.. Names(storage, "folders", "name"), .. Names(storage, "files", "title")]);
    }

    [Fact]
    public async Task ClosedStorageStillShowsItsFiles()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var (character, group) = await CharacterWithGroupAsync();
        await data.FileAsync(StorageTestData.On(character, group), "Orders");
        await SetGroupAsync(character, group, has: false);

        var storage = await GetAsync(client, token, StoragePath(StorageTestData.On(character, group)));

        Assert.Equal(["Orders"], Names(storage, "files", "title"));
    }

    [Fact]
    public async Task ItemsAtLevelZeroAreNoGates()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();
        var folder = await data.FolderAsync(owner);
        await data.FileAsync(owner, parentFolderId: folder.ItemId);

        var storage = await GetAsync(client, token, StoragePath(owner));

        Assert.Equal(
            [(0, 0, false), (0, 0, false)],
            storage.Property("folders").EnumerateArray().Concat(storage.Property("files").EnumerateArray())
                .Select(item => (item.GetProperty("encryptionLevel").GetInt32(), item.GetProperty("inheritedLevel").GetInt32(),
                    item.GetProperty("isGate").GetBoolean())));
    }

    [Fact]
    public async Task GatedTreeShowsEachItemsOwnAndInheritedLevel()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();
        var vault = await data.FolderAsync(owner, "Vault");
        await data.FileAsync(owner, "Same level", parentFolderId: vault.ItemId);
        await data.FileAsync(owner, "Higher level", parentFolderId: vault.ItemId);
        await SetLevelsAsync(owner, new Dictionary<string, int> { ["Vault"] = 3, ["Same level"] = 3, ["Higher level"] = 5 });

        var storage = await GetAsync(client, token, StoragePath(owner));

        Assert.Equal(
            [("Vault", 3, 0, true), ("Same level", 3, 3, false), ("Higher level", 5, 3, true)],
            storage.Property("folders").EnumerateArray().Select(item => item.GetProperty("name").GetString())
                .Concat(storage.Property("files").EnumerateArray().Select(item => item.GetProperty("title").GetString()))
                .Zip(storage.Property("folders").EnumerateArray().Concat(storage.Property("files").EnumerateArray()),
                    (name, item) => (name, item.GetProperty("encryptionLevel").GetInt32(),
                        item.GetProperty("inheritedLevel").GetInt32(), item.GetProperty("isGate").GetBoolean())));
    }

    [Fact]
    public async Task TopOfTheTreeOpensAtTheLevelOfTheStorage()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();
        await data.FileAsync(owner, "Below");
        await data.FileAsync(owner, "Same");
        await data.FileAsync(owner, "Above");
        await SetLevelsAsync(owner, new Dictionary<string, int> { ["Below"] = 2, ["Same"] = 3, ["Above"] = 4 }, storageLevel: 3);

        var storage = await GetAsync(client, token, StoragePath(owner));

        Assert.Equal(
            [("Above", 3, true), ("Below", 3, false), ("Same", 3, false)],
            storage.Property("files").EnumerateArray()
                .Select(item => (item.GetProperty("title").GetString(), item.GetProperty("inheritedLevel").GetInt32(),
                    item.GetProperty("isGate").GetBoolean()))
                .OrderBy(item => item.Item1, StringComparer.Ordinal));
    }

    [Fact]
    public async Task RemovedFilesAreNotShown()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();
        var file = await data.FileAsync(owner, "Gone");
        await data.FileAsync(owner, "Kept");
        await data.Commands.RemoveAsync(owner, StorageAction.RemoveFile, Guid.NewGuid(), file.ItemId, file.Version, Token);

        var storage = await GetAsync(client, token, StoragePath(owner));

        Assert.Equal(["Kept"], Names(storage, "files", "title"));
    }

    [Fact]
    public async Task UnusedStorageShowsEmpty()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();

        var storage = await GetAsync(client, token, StoragePath(owner));

        Assert.Equal((0, 0), (storage.Property("folders").GetArrayLength(), storage.Property("files").GetArrayLength()));
    }

    [Fact]
    public async Task OpeningAnUnusedStorageStoresNothing()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();

        await GetAsync(client, token, StoragePath(owner));

        Assert.Null(await data.StoredAsync(owner));
    }

    [Fact]
    public async Task FileShowsItsBodyAsWritten()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();
        var file = await data.FileAsync(owner, body: "Run **now**.");

        var read = await GetAsync(client, token, FilePath(owner, file.ItemId));

        Assert.Equal("Run **now**.", read.Property("body").GetString());
    }

    [Fact]
    public async Task FileCarriesTheMediaItPlaces()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();
        var picture = await data.UploadPictureAsync();
        var copy = await data.CopiedAsync(owner, body: NewsTestData.Embed(picture));

        var read = await GetAsync(client, token, FilePath(owner, copy.ItemId));

        Assert.Equal([picture.MediaId], read.Property("media").EnumerateArray().Select(item => item.GetProperty("mediaId").GetGuid()));
    }

    [Fact]
    public async Task RemovedFileIsNotFound()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();
        var file = await data.FileAsync(owner);
        await data.Commands.RemoveAsync(owner, StorageAction.RemoveFile, Guid.NewGuid(), file.ItemId, file.Version, Token);

        using var response = await SendAsync(client, token, FilePath(owner, file.ItemId));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task MissingCharacterIsNotFound()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);

        using var response = await SendAsync(client, token, StoragesPath(Guid.NewGuid()));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task NetworkWithoutAStorageIsNotFound()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(client);
        var owner = await data.OwnerAsync();
        var other = await data.Roster.CreateNetworkAsync("crew");

        using var response = await SendAsync(client, token, StoragePath(owner with { NetworkId = other.NetworkId }));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task OnlyTheLevelOfTheStorageCanBeChanged()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(client);
        var owner = await data.OwnerAsync();
        var picture = await data.UploadPictureAsync();
        var copy = await data.CopiedAsync(owner, body: NewsTestData.Embed(picture));

        var resources = new[]
        {
            await GetAsync(client, token, StoragesPath(owner.CharacterId)),
            await GetAsync(client, token, StoragePath(owner)),
            await GetAsync(client, token, FilePath(owner, copy.ItemId))
        };

        Assert.Equal(["set-storage-level"], resources.SelectMany(Actions));
    }

    [Theory]
    [MemberData(nameof(EveryPath))]
    public async Task EveryRequestNeedsAnAdministratorSession(string path)
    {
        using var client = CreateClient(factory);

        using var response = await client.GetAsync($"{CharactersPath}{path}", Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static string CharacterPath(Guid characterId) => $"{CharactersPath}/{characterId:D}";

    private static string StoragesPath(Guid characterId) => $"{CharacterPath(characterId)}/storages";

    private static string StoragePath(StorageOwner owner) => $"{StoragesPath(owner.CharacterId)}/{owner.NetworkId:D}";

    private static string FilePath(StorageOwner owner, Guid fileId) => $"{StoragePath(owner)}/files/{fileId:D}";

    private static string SearchPath(string search) => $"{CharactersPath}?search={Uri.EscapeDataString(search)}";

    private static Guid?[] StorageIds(SirenDocument storages) =>
    [
        .. storages.Entities()
            .Select(entity => entity.GetProperty("properties"))
            .Select(storage => storage.TryGetProperty("storageId", out var id) && id.ValueKind != JsonValueKind.Null
                ? id.GetGuid()
                : (Guid?)null)
    ];

    private static Guid[] FoundIds(SirenDocument characters) =>
        [.. characters.Entities().Select(entity => entity.GetProperty("properties").GetProperty("characterId").GetGuid())];

    private static string? NavigationHref(SirenDocument root, string rel) =>
        root.Root.GetProperty("links").EnumerateArray()
            .Where(link => link.GetProperty("rel").EnumerateArray().Select(value => value.GetString())
                .ToHashSet().IsSupersetOf([SirenRelations.Navigation, rel]))
            .Select(link => link.GetProperty("href").GetString())
            .FirstOrDefault();

    private static IEnumerable<(string Code, bool IsOpen)> Storages(SirenDocument storages) =>
        storages.Entities()
            .Select(entity => entity.GetProperty("properties"))
            .Select(storage => (storage.GetProperty("networkCode").GetString()!, storage.GetProperty("isOpen").GetBoolean()));

    private static string?[] Names(SirenDocument storage, string list, string name) =>
        [.. storage.Property(list).EnumerateArray().Select(item => item.GetProperty(name).GetString())];

    /// <summary>The names of the actions of the resource and of its sub-entities, such as the media a file carries.</summary>
    private static IEnumerable<string?> Actions(SirenDocument resource) =>
        resource.ActionNames().Concat(resource.Entities().SelectMany(entity => new SirenDocument(entity).ActionNames()));

    private async Task<(CharacterSummary Character, NetworkSummary Group)> CharacterWithGroupAsync()
    {
        var inboxes = await data.Roster.CreateNetworkAsync("dock");
        var group = await data.Roster.CreateNetworkAsync("crew");
        return (await data.Roster.CreateCharacterInAsync("Kira", inboxes, true, group), group);
    }

    /// <summary>
    /// Writes encryption levels straight into the stored Storage, since no command sets them until encryption comes
    /// (SPEC-22 row 86).
    /// </summary>
    private async Task SetLevelsAsync(StorageOwner owner, IReadOnlyDictionary<string, int> levels, int storageLevel = 0)
    {
        var stored = (await data.StoredAsync(owner))!;
        var leveled = stored with
        {
            ProtectionLevel = storageLevel,
            Folders = [.. stored.Folders.Select(folder => folder with { EncryptionLevel = levels.GetValueOrDefault(folder.Name) })],
            Files = [.. stored.Files.Select(file => file with { EncryptionLevel = levels.GetValueOrDefault(file.Title) })]
        };
        leveled.Version = stored.Version;
        await using var session = data.Store.LightweightSession();
        session.Store(leveled);
        await session.SaveChangesAsync(Token);
    }

    /// <summary>Retires the character, since only a retired or dead character can be archived, then archives it.</summary>
    private async Task ArchiveAsync(CharacterSummary character)
    {
        var current = (await data.Roster.Characters.GetCharacterAsync(character.CharacterId, Token))!;
        var retired = CharacterDefinitions.From(current) with { Status = CharacterStatus.Retired };
        Assert.NotNull((await data.Roster.Characters.UpdateCharacterAsync(current.CharacterId, current.Version, retired, Token)).Value);
        Assert.NotNull((await data.Roster.Characters.ArchiveCharacterAsync(character.CharacterId, Token)).Value);
    }

    private async Task SetGroupAsync(CharacterSummary character, NetworkSummary group, bool has)
    {
        var current = (await data.Roster.Characters.GetCharacterAsync(character.CharacterId, Token))!;
        var others = current.NetworkIds.Where(id => id != group.NetworkId);
        var definition = CharacterDefinitions.From(current) with
        {
            NetworkIds = has ? [.. others, group.NetworkId] : [.. others]
        };
        Assert.NotNull((await data.Roster.Characters.UpdateCharacterAsync(current.CharacterId, current.Version, definition,
            Token)).Value);
    }

    private Task<string> TokenAsync(HttpClient client, string role) =>
        role == "reader" ? ReaderTokenAsync(client) : AdministratorTokenAsync(client);

    private Task<string> AdministratorTokenAsync(HttpClient client) => DeviceApi.AdministratorTokenAsync(factory, client);

    private Task<string> ReaderTokenAsync(HttpClient client) => DeviceApi.ReaderTokenAsync(factory, client);

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string token, string path) =>
        DeviceApi.SendAsync(client, HttpMethod.Get, path, token);

    private static async Task<SirenDocument> GetAsync(HttpClient client, string token, string path)
    {
        using var response = await SendAsync(client, token, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }
}
