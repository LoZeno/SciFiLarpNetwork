using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Media;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Media;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.News;
using SciFiLarpNetwork.Common.Siren;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Storages;

/// <summary>The signed-in character's own Storage over HTTP, and player media access (WEBFORM-08).</summary>
[Collection("Storages database")]
public sealed class StorageApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string StoragePath = "/local/api/v1/device/storage";

    private readonly ContactsTestData data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static TheoryData<string, string, object?> EveryRequest => new()
    {
        { "GET", "", null },
        { "GET", $"/files/{Guid.Empty:D}", null },
        { "POST", "/folders", new { requestId = Guid.NewGuid(), name = "Notes" } },
        { "POST", "/files", new { requestId = Guid.NewGuid(), title = "Memo", body = "Run." } },
        { "POST", "/closed-requests", new { requestId = Guid.NewGuid(), action = "addFile" } },
        { "POST", "/body-preview", new { body = "Run." } }
    };

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task StorageListsItsFoldersAndFiles()
    {
        var kira = await data.SignedInAsync();
        var folder = await AddedAsync(kira, "/folders", new { requestId = Guid.NewGuid(), name = "Notes" });
        await AddedAsync(kira, "/files", new { requestId = Guid.NewGuid(), parentFolderId = folder.ItemId, title = "Memo", body = "Run." });

        var storage = await ReadAsync(await data.SendAsync(kira, HttpMethod.Get, StoragePath));

        Assert.Equal(
            ["Notes", "Memo"],
            storage.Root.GetProperty("entities").EnumerateArray()
                .Select(entity => entity.GetProperty("properties"))
                .Select(item => (item.TryGetProperty("name", out var name) ? name : item.GetProperty("title")).GetString()));
    }

    [Fact]
    public async Task FileShowsItsBodyAsTypedAndAsBlocks()
    {
        var kira = await data.SignedInAsync();
        var file = await AddedAsync(kira, "/files", new { requestId = Guid.NewGuid(), title = "Memo", body = "Run **now**." });

        var read = await ReadAsync(await data.SendAsync(kira, HttpMethod.Get, $"{StoragePath}/files/{file.ItemId:D}"));

        Assert.Equal(("Run **now**.", "now"), (read.Property("body").GetString(),
            read.Property("bodyBlocks")[0].GetProperty("inlines")[1].GetProperty("text").GetString()));
    }

    [Fact]
    public async Task AnotherCharactersFileIsNotFound()
    {
        var kira = await data.SignedInAsync();
        var file = await AddedAsync(kira, "/files", new { requestId = Guid.NewGuid(), title = "Memo", body = "Run." });
        var vex = await data.SignedInAsync("Vex", "vex");

        using var response = await data.SendAsync(vex, HttpMethod.Get, $"{StoragePath}/files/{file.ItemId:D}");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task StaleEditIsRefusedAsChangedOnAnotherDevice()
    {
        var kira = await data.SignedInAsync();
        var file = await AddedAsync(kira, "/files", new { requestId = Guid.NewGuid(), title = "Memo", body = "Run." });
        await EditAsync(kira, file, "Orders");

        using var response = await EditAsync(kira, file, "Other");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.changedOnAnotherDevice"), await ErrorAsync(response));
    }

    [Fact]
    public async Task StaleMoveIsRefusedAsChangedOnAnotherDevice()
    {
        var kira = await data.SignedInAsync();
        var folder = await AddedAsync(kira, "/folders", new { requestId = Guid.NewGuid(), name = "Notes" });
        var file = await AddedAsync(kira, "/files", new { requestId = Guid.NewGuid(), title = "Memo", body = "Run." });
        await EditAsync(kira, file, "Orders");

        using var response = await data.SendAsync(kira, HttpMethod.Post, $"{StoragePath}/files/{file.ItemId:D}/move",
            new { requestId = Guid.NewGuid(), version = file.Version, parentFolderId = folder.ItemId, levelBefore = 0, levelAfter = 0 });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.changedOnAnotherDevice"), await ErrorAsync(response));
    }

    [Fact]
    public async Task StaleRemovalIsRefusedAsChangedOnAnotherDevice()
    {
        var kira = await data.SignedInAsync();
        var folder = await AddedAsync(kira, "/folders", new { requestId = Guid.NewGuid(), name = "Notes" });
        using var renamed = await data.SendAsync(kira, HttpMethod.Put, $"{StoragePath}/folders/{folder.ItemId:D}",
            new { requestId = Guid.NewGuid(), version = folder.Version, name = "Orders" });

        using var response = await data.SendAsync(kira, HttpMethod.Delete, $"{StoragePath}/folders/{folder.ItemId:D}",
            new { requestId = Guid.NewGuid(), version = folder.Version });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.changedOnAnotherDevice"), await ErrorAsync(response));
    }

    [Fact]
    public async Task RepeatedEditAnswersItsFirstResult()
    {
        var kira = await data.SignedInAsync();
        var file = await AddedAsync(kira, "/files", new { requestId = Guid.NewGuid(), title = "Memo", body = "Run." });
        var requestId = Guid.NewGuid();
        var first = await SavedAsync(await EditAsync(kira, file, "Orders", requestId));

        var again = await SavedAsync(await EditAsync(kira, file, "Orders", requestId));

        Assert.Equal(first, again);
    }

    [Fact]
    public async Task RepeatedMoveAnswersItsFirstResult()
    {
        var kira = await data.SignedInAsync();
        var folder = await AddedAsync(kira, "/folders", new { requestId = Guid.NewGuid(), name = "Notes" });
        var file = await AddedAsync(kira, "/files", new { requestId = Guid.NewGuid(), title = "Memo", body = "Run." });
        var move = new { requestId = Guid.NewGuid(), version = file.Version, parentFolderId = folder.ItemId, levelBefore = 0, levelAfter = 0 };
        var path = $"{StoragePath}/files/{file.ItemId:D}/move";
        var first = await SavedAsync(await data.SendAsync(kira, HttpMethod.Post, path, move));

        var again = await SavedAsync(await data.SendAsync(kira, HttpMethod.Post, path, move));

        Assert.Equal(first, again);
    }

    [Fact]
    public async Task RepeatedRemovalAnswersItsFirstResult()
    {
        var kira = await data.SignedInAsync();
        var file = await AddedAsync(kira, "/files", new { requestId = Guid.NewGuid(), title = "Memo", body = "Run." });
        var removal = new { requestId = Guid.NewGuid(), version = file.Version };
        var path = $"{StoragePath}/files/{file.ItemId:D}";
        using var first = await data.SendAsync(kira, HttpMethod.Delete, path, removal);

        using var again = await data.SendAsync(kira, HttpMethod.Delete, path, removal);

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (first.StatusCode, again.StatusCode));
    }

    [Fact]
    public async Task RemovalAnswersWithOnlyTheStorageLink()
    {
        var kira = await data.SignedInAsync();
        var file = await AddedAsync(kira, "/files", new { requestId = Guid.NewGuid(), title = "Memo", body = "Run." });

        var removed = await ReadAsync(await data.SendAsync(kira, HttpMethod.Delete, $"{StoragePath}/files/{file.ItemId:D}",
            new { requestId = Guid.NewGuid(), version = file.Version }));

        Assert.Equal((null, "", true), (removed.LinkHref("item"), string.Join(',', removed.ActionNames()),
            removed.LinkHref(SirenRelations.Storage) is not null));
    }

    [Fact]
    public async Task RepeatedAddMakesOneFile()
    {
        var kira = await data.SignedInAsync();
        var add = new { requestId = Guid.NewGuid(), title = "Memo", body = "Run." };
        var first = await AddedAsync(kira, "/files", add);

        var again = await AddedAsync(kira, "/files", add);

        Assert.Equal(first, again);
    }

    [Fact]
    public async Task ClosedRequestTellsWhatItSaved()
    {
        var kira = await data.SignedInAsync();
        var requestId = Guid.NewGuid();
        var file = await AddedAsync(kira, "/files", new { requestId, title = "Memo", body = "Run." });

        var closed = await ReadAsync(await data.SendAsync(kira, HttpMethod.Post, $"{StoragePath}/closed-requests",
            new { requestId, action = "addFile" }));

        Assert.Equal((true, file.ItemId), (closed.Property("succeeded").GetBoolean(), closed.Property("itemId").GetGuid()));
    }

    [Fact]
    public async Task PictureInAWrittenFileIsRefused()
    {
        var kira = await data.SignedInAsync();
        var picture = await UploadAsync(NewsTestData.Picture());

        using var response = await data.SendAsync(kira, HttpMethod.Post, $"{StoragePath}/files",
            new { requestId = Guid.NewGuid(), title = "Memo", body = NewsTestData.Embed(picture) });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.playerMediaNotAllowed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task VideoOptionsOnAKeptPictureAreRefusedAsOptionsOnPicture()
    {
        var kira = await data.SignedInAsync();
        var picture = await UploadAsync(NewsTestData.Picture());
        var owner = await OwnerOfAsync(kira);
        var copy = (await factory.Services.GetRequiredService<IStorageCopyService>().CopyAsync(owner, Guid.NewGuid(),
            StorageTestData.Copy(body: NewsTestData.Embed(picture)), Token)).Value!;

        using var response = await data.SendAsync(kira, HttpMethod.Put, $"{StoragePath}/files/{copy.ItemId:D}",
            new
            {
                requestId = Guid.NewGuid(),
                version = copy.Version,
                title = "Supply run",
                body = NewsTestData.Embed(picture, "autoplay")
            });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.optionsOnPicture"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData("", "", "errors.missingMediaText")]
    [InlineData("Map", "mute", "errors.invalidMediaReference")]
    public async Task KeptPictureWithABrokenEmbedAnswersItsOwnError(string alt, string options, string expected)
    {
        var kira = await data.SignedInAsync();
        var picture = await UploadAsync(NewsTestData.Picture());
        var owner = await OwnerOfAsync(kira);
        var copy = (await factory.Services.GetRequiredService<IStorageCopyService>().CopyAsync(owner, Guid.NewGuid(),
            StorageTestData.Copy(body: NewsTestData.Embed(picture)), Token)).Value!;

        using var response = await data.SendAsync(kira, HttpMethod.Put, $"{StoragePath}/files/{copy.ItemId:D}",
            new
            {
                requestId = Guid.NewGuid(),
                version = copy.Version,
                title = "Supply run",
                body = NewsTestData.Embed(picture with { Name = alt }, options)
            });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, expected), await ErrorAsync(response));
    }

    [Fact]
    public async Task KeptPictureRepeatedPastTheLimitAnswersTheMediaLimit()
    {
        var kira = await data.SignedInAsync();
        var picture = await UploadAsync(NewsTestData.Picture());
        var owner = await OwnerOfAsync(kira);
        var copy = (await factory.Services.GetRequiredService<IStorageCopyService>().CopyAsync(owner, Guid.NewGuid(),
            StorageTestData.Copy(body: NewsTestData.Embed(picture)), Token)).Value!;

        using var response = await data.SendAsync(kira, HttpMethod.Put, $"{StoragePath}/files/{copy.ItemId:D}",
            new
            {
                requestId = Guid.NewGuid(),
                version = copy.Version,
                title = "Supply run",
                body = string.Join("\n\n", Enumerable.Repeat(NewsTestData.Embed(picture), 11))
            });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.tooManyDatapadFileMedia"),
            await ErrorAsync(response));
    }

    [Fact]
    public async Task FullStorageIsRefused()
    {
        var kira = await data.SignedInAsync();
        var owner = await OwnerOfAsync(kira);
        var commands = factory.Services.GetRequiredService<IStorageCommandService>();
        for (var index = 0; index < 200; index++)
        {
            await commands.AddFolderAsync(owner, Guid.NewGuid(), new NewStorageItem(null, $"Folder {index}"), Token);
        }

        using var response = await data.SendAsync(kira, HttpMethod.Post, $"{StoragePath}/folders",
            new { requestId = Guid.NewGuid(), name = "One more" });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.storageFull"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData(true, "video")]
    [InlineData(false, "picture")]
    public async Task CopiedMediaReachesTheClientByItsKind(bool isVideo, string kind)
    {
        var kira = await data.SignedInAsync();
        var media = await UploadAsync(isVideo ? NewsTestData.Video() : NewsTestData.Picture());
        var copy = await factory.Services.GetRequiredService<IStorageCopyService>().CopyAsync(await OwnerOfAsync(kira), Guid.NewGuid(),
            new StorageCopy("Supply run", NewsTestData.Embed(media),
                new StorageCopySource(StorageCopySourceKind.Message, Guid.NewGuid()), LowestStorageLevel: 0), Token);

        var read = await ReadAsync(await data.SendAsync(kira, HttpMethod.Get, $"{StoragePath}/files/{copy.Value!.ItemId:D}"));

        Assert.Equal(kind, read.Property("bodyBlocks")[0].GetProperty("mediaKind").GetString());
    }

    [Fact]
    public async Task HomeOffersTheStorage()
    {
        var kira = await data.SignedInAsync(inbox: null);

        var session = await ReadAsync(await data.SendAsync(kira, HttpMethod.Get, "/local/api/v1/device/character-session"));

        Assert.Contains("urn:scifilarnetwork:rels:storage", JsonSerializer.Serialize(session.Root));
    }

    [Theory]
    [MemberData(nameof(EveryRequest))]
    public async Task EveryRequestNeedsACharacterSession(string method, string path, object? payload)
    {
        var kira = await data.SignedInAsync();

        using var response = await data.SendAsync(kira with { Cookies = kira.Cookies.Split(';')[0] },
            HttpMethod.Parse(method), StoragePath + path, payload);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SignedInCharacterLoadsMediaContent()
    {
        var kira = await data.SignedInAsync();
        var picture = await UploadAsync(NewsTestData.Picture());

        using var response = await data.SendAsync(kira, HttpMethod.Get, $"/local/api/v1/device/media/{picture.MediaId:D}/content");

        Assert.Equal((HttpStatusCode.OK, "image/png"), (response.StatusCode, response.Content.Headers.ContentType?.MediaType));
    }

    [Fact]
    public async Task MediaContentNeedsACharacterSession()
    {
        var kira = await data.SignedInAsync();
        var picture = await UploadAsync(NewsTestData.Picture());

        using var response = await data.SendAsync(kira with { Cookies = kira.Cookies.Split(';')[0] }, HttpMethod.Get,
            $"/local/api/v1/device/media/{picture.MediaId:D}/content");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PlayersGetNoMediaList()
    {
        var kira = await data.SignedInAsync();

        using var response = await data.SendAsync(kira, HttpMethod.Get, "/local/api/v1/device/media");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AdministratorMediaEndpointRefusesACharacterSession()
    {
        var kira = await data.SignedInAsync();
        var picture = await UploadAsync(NewsTestData.Picture());

        using var response = await data.SendAsync(kira, HttpMethod.Get, $"/local/api/v1/media/{picture.MediaId:D}/content");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<StorageOwner> OwnerOfAsync(SignedInCharacter character)
    {
        var current = await factory.Services.GetRequiredService<ICharacterService>()
            .GetCharacterAsync(character.Summary.CharacterId, Token);
        return new StorageOwner(character.Summary.CharacterId, current!.Inboxes.Single().NetworkId);
    }

    private Task<HttpResponseMessage> EditAsync(SignedInCharacter character, SavedItem file, string title, Guid? requestId = null) =>
        data.SendAsync(character, HttpMethod.Put, $"{StoragePath}/files/{file.ItemId:D}",
            new { requestId = requestId ?? Guid.NewGuid(), version = file.Version, title, body = "Run." });

    private async Task<SavedItem> AddedAsync(SignedInCharacter character, string path, object payload)
    {
        using var response = await data.SendAsync(character, HttpMethod.Post, StoragePath + path, payload);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await SavedAsync(response);
    }

    private static async Task<SavedItem> SavedAsync(HttpResponseMessage response)
    {
        using (response)
        {
            var document = await ReadAsync(response);
            return new SavedItem(document.Property("itemId").GetGuid(), document.Property("version").GetInt64());
        }
    }

    private async Task<MediaSummary> UploadAsync(byte[] content)
    {
        using var stream = new MemoryStream(content);
        return (await factory.Services.GetRequiredService<IMediaLibraryService>()
            .UploadMediaAsync("Dock map", MediaOrigin.Messages, stream, Token)).Value!;
    }

    private sealed record SavedItem(Guid ItemId, long Version);
}
