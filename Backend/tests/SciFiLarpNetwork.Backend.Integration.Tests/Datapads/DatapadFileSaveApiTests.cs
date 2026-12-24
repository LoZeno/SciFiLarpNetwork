using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.News;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary><b>Save to Storage</b> on an open datapad file over HTTP (WEBFORM-17).</summary>
[Collection("Datapads database")]
public sealed class DatapadFileSaveApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly DatapadReaderTestData data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task CopyKeepsTheTitleAndTextAtTheTopOfTheStorageWithoutALevel()
    {
        var kira = await data.Characters.SignedInAsync();
        var (_, fileId) = await data.DatapadWithFileAsync();

        var file = await SavedFileAsync(kira, await data.OpeningIdAsync(kira), fileId);

        Assert.Equal(("Memo", "Run **now**.", 0, true), (file.Property("title").GetString(),
            file.Property("body").GetString(), file.Property("encryptionLevel").GetInt32(), IsAtTheTop(file)));
    }

    [Fact]
    public async Task CopyKeepsItsPicture()
    {
        var kira = await data.Characters.SignedInAsync();
        var picture = await data.Datapads.UploadPictureAsync();
        var (_, fileId) = await data.DatapadWithFileAsync(body: NewsTestData.Embed(picture));

        var file = await SavedFileAsync(kira, await data.OpeningIdAsync(kira), fileId);

        Assert.Equal(picture.MediaId, file.Property("bodyBlocks")[0].GetProperty("mediaId").GetGuid());
    }

    [Fact]
    public async Task SecondCopyTakesANumberedTitle()
    {
        var kira = await data.Characters.SignedInAsync();
        var (_, fileId) = await data.DatapadWithFileAsync();
        var openingId = await data.OpeningIdAsync(kira);
        await SavedFileAsync(kira, openingId, fileId);

        var second = await SavedFileAsync(kira, openingId, fileId);

        Assert.Equal("Memo (2)", second.Property("title").GetString());
    }

    [Fact]
    public async Task RepeatedSaveReturnsTheFirstCopy()
    {
        var kira = await data.Characters.SignedInAsync();
        var (_, fileId) = await data.DatapadWithFileAsync();
        var openingId = await data.OpeningIdAsync(kira);
        var requestId = Guid.NewGuid();
        using var first = await data.SaveAsync(kira, openingId, fileId, requestId);

        using var again = await data.SaveAsync(kira, openingId, fileId, requestId);

        Assert.Equal((await ReadAsync(first)).Property("itemId").GetGuid(),
            (await ReadAsync(again)).Property("itemId").GetGuid());
    }

    [Fact]
    public async Task SaveWithoutARequestIdIsRefused()
    {
        var kira = await data.Characters.SignedInAsync();
        var (_, fileId) = await data.DatapadWithFileAsync();

        using var response = await data.SaveAsync(kira, await data.OpeningIdAsync(kira), fileId, Guid.Empty);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task FullStorageRefusesTheCopy()
    {
        var kira = await data.Characters.SignedInAsync();
        var (_, fileId) = await data.DatapadWithFileAsync();
        var openingId = await data.OpeningIdAsync(kira);
        await FillStorageAsync(kira);

        using var response = await data.SaveAsync(kira, openingId, fileId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.storageFull"), await ErrorAsync(response));
    }

    private static bool IsAtTheTop(SirenDocument file) =>
        !file.Root.GetProperty("properties").TryGetProperty("parentFolderId", out var parent)
        || parent.ValueKind == JsonValueKind.Null;

    private async Task<SirenDocument> SavedFileAsync(SignedInCharacter character, Guid openingId, Guid fileId)
    {
        using var saved = await data.SaveAsync(character, openingId, fileId);
        Assert.Equal(HttpStatusCode.Created, saved.StatusCode);
        return await ReadAsync(await data.Characters.SendAsync(character, HttpMethod.Get,
            saved.Headers.Location!.OriginalString));
    }

    private async Task FillStorageAsync(SignedInCharacter character)
    {
        var current = await factory.Services.GetRequiredService<ICharacterService>()
            .GetCharacterAsync(character.Summary.CharacterId, Token);
        var owner = new StorageOwner(character.Summary.CharacterId, current!.Inboxes.Single().NetworkId);
        var commands = factory.Services.GetRequiredService<IStorageCommandService>();
        for (var index = 0; index < 200; index++)
        {
            await commands.AddFolderAsync(owner, Guid.NewGuid(), new NewStorageItem(null, $"Folder {index}"), Token);
        }
    }
}
