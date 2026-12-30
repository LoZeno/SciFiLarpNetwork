using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Datapads.DatapadReaderTestData;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary>What an opened datapad shows over HTTP, and when its opening stops working (WEBFORM-17).</summary>
[Collection("Datapads database")]
public sealed class OpenedDatapadApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot NoLongerWorks = new(HttpStatusCode.Gone, "errors.datapadNoLongerWorks");

    private static readonly ErrorSnapshot NotFound = new(HttpStatusCode.NotFound, "errors.notFound");

    private readonly DatapadReaderTestData data = new(factory);

    /// <summary>Every request that names an opening: its method, and its address after the opening's.</summary>
    public static TheoryData<string, string> OpeningRequests => new()
    {
        { "GET", "" },
        { "GET", "/files/{0}" },
        { "POST", "/files/{0}/saved-copies" }
    };

    /// <summary>Every request that names a file: its method, and its address after the file's.</summary>
    public static TheoryData<string, string> FileRequests => new()
    {
        { "GET", "" },
        { "POST", "/saved-copies" }
    };

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task OpenedDatapadListsItsFoldersAndFiles()
    {
        var kira = await data.Characters.SignedInAsync();
        var (datapad, folderId) = await data.Datapads.FolderAsync(await data.DatapadAsync());
        await data.Datapads.FileAsync(datapad, DatapadTestData.File(folderId));
        var openingId = await data.OpeningIdAsync(kira);

        var opened = await ReadAsync(await RequestAsync(kira, "GET", OpeningPath(openingId)));

        Assert.Equal([("Reports", false), ("Memo", false)], ItemsOf(opened));
    }

    [Fact]
    public async Task FileShowsItsTitleAndText()
    {
        var kira = await data.Characters.SignedInAsync();
        var (_, fileId) = await data.DatapadWithFileAsync();
        var openingId = await data.OpeningIdAsync(kira);

        var file = await ReadAsync(await RequestAsync(kira, "GET", FilePath(openingId, fileId)));

        Assert.Equal(("Memo", "now"), (file.Property("title").GetString(),
            file.Property("bodyBlocks")[0].GetProperty("inlines")[1].GetProperty("text").GetString()));
    }

    [Fact]
    public async Task ProtectedDatapadSendsOnlyItsName()
    {
        var kira = await data.Characters.SignedInAsync();
        await data.Datapads.FileAsync(await data.DatapadAsync(hackingDifficulty: 2), DatapadTestData.File());

        var opened = await data.OpenedAsync(kira);

        Assert.Equal(("Captain's log", true, 0),
            (opened.Property("name").GetString(), opened.Property("isProtected").GetBoolean(), ItemsOf(opened).Length));
    }

    [Fact]
    public async Task DatapadProtectedAfterItWasOpenedHidesItsTree()
    {
        var kira = await data.Characters.SignedInAsync();
        var (datapad, _) = await data.DatapadWithFileAsync();
        var openingId = await data.OpeningIdAsync(kira);
        await data.ChangeAsync(datapad, hackingDifficulty: 1);

        var opened = await ReadAsync(await RequestAsync(kira, "GET", OpeningPath(openingId)));

        Assert.Empty(ItemsOf(opened));
    }

    [Fact]
    public async Task LockedFolderSendsNothingOfWhatItHolds()
    {
        var kira = await data.Characters.SignedInAsync();
        var (datapad, vaultId) = await data.Datapads.FolderAsync(await data.DatapadAsync(), "Vault", encryptionLevel: 3);
        (datapad, var innerId) = await data.Datapads.FolderAsync(datapad, "Inner", vaultId);
        await data.Datapads.FileAsync(datapad, DatapadTestData.File(innerId, "Secret plan"));

        var opened = await data.OpenedAsync(kira);

        Assert.Equal([("Vault", true)], ItemsOf(opened));
    }

    [Fact]
    public async Task LockedFileIsListedWithoutAnAddress()
    {
        var kira = await data.Characters.SignedInAsync();
        await data.Datapads.FileAsync(await data.DatapadAsync(), DatapadTestData.File(encryptionLevel: 1));

        var file = Assert.Single((await data.OpenedAsync(kira)).Entities());

        Assert.False(file.TryGetProperty("href", out var href) && href.ValueKind != JsonValueKind.Null);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task OnlyAnOpenFolderTellsItsVersion(int encryptionLevel, bool isTold)
    {
        var kira = await data.Characters.SignedInAsync();
        await data.Datapads.FolderAsync(await data.DatapadAsync(), encryptionLevel: encryptionLevel);

        var folder = Assert.Single((await data.OpenedAsync(kira)).Entities());

        Assert.Equal(isTold, folder.GetProperty("properties").TryGetProperty("version", out _));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task OnlyAnOpenFileTellsItsVersion(int encryptionLevel, bool isTold)
    {
        var kira = await data.Characters.SignedInAsync();
        await data.Datapads.FileAsync(await data.DatapadAsync(), DatapadTestData.File(encryptionLevel: encryptionLevel));

        var file = Assert.Single((await data.OpenedAsync(kira)).Entities());

        Assert.Equal(isTold, file.GetProperty("properties").TryGetProperty("version", out _));
    }

    [Theory]
    [MemberData(nameof(FileRequests))]
    public async Task FileOfAProtectedDatapadCanBeNeitherReadNorCopied(string method, string path)
    {
        var kira = await data.Characters.SignedInAsync();
        var (_, fileId) = await data.Datapads.FileAsync(await data.DatapadAsync(hackingDifficulty: 2), DatapadTestData.File());
        var openingId = await data.OpeningIdAsync(kira);

        using var response = await RequestAsync(kira, method, FilePath(openingId, fileId) + path);

        Assert.Equal(NotFound, await ErrorAsync(response));
    }

    [Theory]
    [MemberData(nameof(FileRequests))]
    public async Task LockedFileCanBeNeitherReadNorCopied(string method, string path)
    {
        var kira = await data.Characters.SignedInAsync();
        var (_, fileId) = await data.Datapads.FileAsync(await data.DatapadAsync(), DatapadTestData.File(encryptionLevel: 1));
        var openingId = await data.OpeningIdAsync(kira);

        using var response = await RequestAsync(kira, method, FilePath(openingId, fileId) + path);

        Assert.Equal(NotFound, await ErrorAsync(response));
    }

    [Theory]
    [MemberData(nameof(FileRequests))]
    public async Task FileInsideALockedFolderCanBeNeitherReadNorCopied(string method, string path)
    {
        var kira = await data.Characters.SignedInAsync();
        var (datapad, vaultId) = await data.Datapads.FolderAsync(await data.DatapadAsync(), "Vault", encryptionLevel: 3);
        var (_, fileId) = await data.Datapads.FileAsync(datapad, DatapadTestData.File(vaultId));
        var openingId = await data.OpeningIdAsync(kira);

        using var response = await RequestAsync(kira, method, FilePath(openingId, fileId) + path);

        Assert.Equal(NotFound, await ErrorAsync(response));
    }

    [Theory]
    [MemberData(nameof(OpeningRequests))]
    public async Task OpeningStopsWorkingWhenTheAccessCodeChanges(string method, string path)
    {
        var kira = await data.Characters.SignedInAsync();
        var (datapad, fileId) = await data.DatapadWithFileAsync();
        var openingId = await data.OpeningIdAsync(kira);
        await data.ChangeAsync(datapad, accessCode: "NEW456");

        using var response = await RequestAsync(kira, method, OpeningPath(openingId) + Filled(path, fileId));

        Assert.Equal(NoLongerWorks, await ErrorAsync(response));
    }

    [Theory]
    [MemberData(nameof(OpeningRequests))]
    public async Task UnknownOpeningIsRefused(string method, string path)
    {
        var kira = await data.Characters.SignedInAsync();
        var (_, fileId) = await data.DatapadWithFileAsync();

        using var response = await RequestAsync(kira, method, OpeningPath(Guid.NewGuid()) + Filled(path, fileId));

        Assert.Equal(NoLongerWorks, await ErrorAsync(response));
    }

    [Theory]
    [MemberData(nameof(OpeningRequests))]
    public async Task OpeningOfAnotherSessionOfTheSameCharacterIsRefused(string method, string path)
    {
        var kira = await data.Characters.SignedInAsync();
        var (_, fileId) = await data.DatapadWithFileAsync();
        var openingId = await data.OpeningIdAsync(kira);
        var again = await data.Characters.SignedInAgainAsync(kira);

        using var response = await RequestAsync(again, method, OpeningPath(openingId) + Filled(path, fileId));

        Assert.Equal(NoLongerWorks, await ErrorAsync(response));
    }

    private static string Filled(string path, Guid fileId) =>
        path.Replace("{0}", fileId.ToString("D"), StringComparison.Ordinal);

    private Task<HttpResponseMessage> RequestAsync(SignedInCharacter character, string method, string path) =>
        data.Characters.SendAsync(character, HttpMethod.Parse(method), path,
            method == "POST" ? new { requestId = Guid.NewGuid(), acceptsLessProtectedCopy = false } : null);
}
