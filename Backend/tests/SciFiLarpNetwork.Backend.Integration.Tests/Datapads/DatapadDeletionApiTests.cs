using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;
using static SciFiLarpNetwork.Backend.Tests.Integration.Datapads.DatapadReaderTestData;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary>Players who delete folders and files from a datapad over HTTP (SPEC-66).</summary>
[Collection("Datapads database")]
public sealed class DatapadDeletionApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot NotFound = new(HttpStatusCode.NotFound, "errors.notFound");

    private static readonly ErrorSnapshot Changed = new(HttpStatusCode.Conflict, "errors.changedOnAnotherDevice");

    private static readonly ErrorSnapshot ReadOnly = new(HttpStatusCode.Conflict, "errors.datapadReadOnly");

    private readonly DatapadReaderTestData _data = new(factory);

    private readonly HackingLogTestData _log = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task DeletedFileLeavesTheDatapad()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, fileId) = await WithFileAsync();
        var openingId = await _data.OpeningIdAsync(kira);

        using var response = await DeleteFileAsync(kira, openingId, datapad, fileId);

        Assert.Equal((HttpStatusCode.OK, 0), (response.StatusCode, ItemsOf(await _data.OpenedAsync(kira)).Length));
    }

    [Fact]
    public async Task DeletedFileNoLongerCountsTowardsTheLimit()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, fileId) = await WithFileAsync();
        for (var index = 1; index < 200; index++)
        {
            await _data.Datapads.FolderAsync(datapad, $"Folder {index}");
        }

        (await DeleteFileAsync(kira, await _data.OpeningIdAsync(kira), datapad, fileId)).Dispose();

        var (_, folderId) = await _data.Datapads.FolderAsync(datapad, "One more");
        Assert.Contains((await CurrentAsync(datapad)).Folders, folder => folder.FolderId == folderId);
    }

    [Fact]
    public async Task EmptyFolderIsDeleted()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, folderId) = await _data.Datapads.FolderAsync(await _data.ReadWriteAsync());

        using var response = await DeleteFolderAsync(kira, await _data.OpeningIdAsync(kira), datapad, folderId);

        Assert.Equal((HttpStatusCode.OK, 0), (response.StatusCode, (await CurrentAsync(datapad)).Folders.Count));
    }

    [Fact]
    public async Task FolderWithALockedFileIsRefusedLikeAnyFullFolder()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, folderId) = await _data.Datapads.FolderAsync(await _data.ReadWriteAsync());
        (datapad, _) = await _data.Datapads.FileAsync(datapad, DatapadTestData.File(folderId, "Secret plan", encryptionLevel: 4));

        using var response = await DeleteFolderAsync(kira, await _data.OpeningIdAsync(kira), datapad, folderId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.datapadFolderNotEmpty"), await ErrorAsync(response));
    }

    [Fact]
    public async Task FileOfAReadOnlyDatapadIsNotDeleted()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, fileId) = await _data.DatapadWithFileAsync();

        using var response = await DeleteFileAsync(kira, await _data.OpeningIdAsync(kira), datapad, fileId);

        Assert.Equal(ReadOnly, await ErrorAsync(response));
    }

    [Fact]
    public async Task DatapadTurnedReadOnlyStopsDeletesAtOnce()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, fileId) = await WithFileAsync();
        var openingId = await _data.OpeningIdAsync(kira);
        await _data.ChangeAsync(datapad);

        using var response = await DeleteFileAsync(kira, openingId, datapad, fileId);

        Assert.Equal(ReadOnly, await ErrorAsync(response));
    }

    [Fact]
    public async Task LockedFileIsNotDeleted()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, fileId) = await _data.Datapads.FileAsync(await _data.ReadWriteAsync(), DatapadTestData.File(encryptionLevel: 1));

        using var response = await DeleteFileAsync(kira, await _data.OpeningIdAsync(kira), datapad, fileId);

        Assert.Equal(NotFound, await ErrorAsync(response));
    }

    [Fact]
    public async Task LockedFileDoesNotTellThatTheVersionIsWrong()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (_, fileId) = await _data.Datapads.FileAsync(await _data.ReadWriteAsync(), DatapadTestData.File(encryptionLevel: 1));

        using var response = await DeleteWithWrongVersionAsync(kira, FilePath(await _data.OpeningIdAsync(kira), fileId));

        Assert.Equal(NotFound, await ErrorAsync(response));
    }

    [Fact]
    public async Task LockedFolderDoesNotTellThatTheVersionIsWrong()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (_, folderId) = await _data.Datapads.FolderAsync(await _data.ReadWriteAsync(), encryptionLevel: 1);

        using var response = await DeleteWithWrongVersionAsync(kira, FolderPath(await _data.OpeningIdAsync(kira), folderId));

        Assert.Equal(NotFound, await ErrorAsync(response));
    }

    [Fact]
    public async Task FileInALockedFolderDoesNotTellThatTheVersionIsWrong()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, folderId) = await _data.Datapads.FolderAsync(await _data.ReadWriteAsync(), encryptionLevel: 1);
        var (_, fileId) = await _data.Datapads.FileAsync(datapad, DatapadTestData.File(folderId));

        using var response = await DeleteWithWrongVersionAsync(kira, FilePath(await _data.OpeningIdAsync(kira), fileId));

        Assert.Equal(NotFound, await ErrorAsync(response));
    }

    [Fact]
    public async Task FileEditedSinceItWasReadIsNotDeleted()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, fileId) = await WithFileAsync();
        await _data.Datapads.Tree.EditFileAsync(datapad.DatapadId, fileId, DatapadTestData.FileOf(datapad, fileId).Version,
            DatapadTestData.File(body: "New text."), DatapadTestData.Token);

        using var response = await DeleteFileAsync(kira, await _data.OpeningIdAsync(kira), datapad, fileId);

        Assert.Equal(Changed, await ErrorAsync(response));
    }

    [Fact]
    public async Task FileDeletedByAnotherPlayerIsRefusedAsChanged()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, fileId) = await WithFileAsync();
        var openingId = await _data.OpeningIdAsync(kira);
        (await DeleteFileAsync(kira, openingId, datapad, fileId)).Dispose();

        using var response = await DeleteFileAsync(kira, openingId, datapad, fileId);

        Assert.Equal(Changed, await ErrorAsync(response));
    }

    [Fact]
    public async Task RepeatedDeleteChangesNothingMore()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, fileId) = await WithFileAsync();
        var openingId = await _data.OpeningIdAsync(kira);
        var requestId = Guid.NewGuid();
        (await DeleteFileAsync(kira, openingId, datapad, fileId, requestId)).Dispose();
        var version = (await _data.Datapads.StoredAsync(datapad.DatapadId)).Version;

        using var again = await DeleteFileAsync(kira, openingId, datapad, fileId, requestId);

        Assert.Equal((HttpStatusCode.OK, version),
            (again.StatusCode, (await _data.Datapads.StoredAsync(datapad.DatapadId)).Version));
    }

    [Fact]
    public async Task RequestIdOfAnotherDeleteIsRefused()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, fileId) = await WithFileAsync();
        (datapad, var otherId) = await _data.Datapads.FileAsync(datapad, DatapadTestData.File(title: "Other"));
        var openingId = await _data.OpeningIdAsync(kira);
        var requestId = Guid.NewGuid();
        (await DeleteFileAsync(kira, openingId, datapad, fileId, requestId)).Dispose();

        using var response = await DeleteFileAsync(kira, openingId, datapad, otherId, requestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestIdInUse"), await ErrorAsync(response));
    }

    [Fact]
    public async Task DeleteWithoutARequestIdIsRefused()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, fileId) = await WithFileAsync();

        using var response = await DeleteFileAsync(kira, await _data.OpeningIdAsync(kira), datapad, fileId, Guid.Empty);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task ClosedRequestNeverDeletesAnything()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, fileId) = await WithFileAsync();
        var requestId = Guid.NewGuid();
        (await CloseAsync(kira, requestId)).Dispose();

        using var response = await DeleteFileAsync(kira, await _data.OpeningIdAsync(kira), datapad, fileId, requestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestCancelled"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ClosingACarriedOutDeleteTellsWhatItDeleted()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, fileId) = await WithFileAsync();
        var requestId = Guid.NewGuid();
        (await DeleteFileAsync(kira, await _data.OpeningIdAsync(kira), datapad, fileId, requestId)).Dispose();

        var closed = await ReadAsync(await CloseAsync(kira, requestId));

        Assert.Equal((true, fileId), (closed.Property("succeeded").GetBoolean(), closed.Property("itemId").GetGuid()));
    }

    [Fact]
    public async Task ClosingWithoutARequestIdIsRefused()
    {
        var kira = await _data.Characters.SignedInAsync();

        using var response = await CloseAsync(kira, Guid.Empty);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OpeningOfAnotherSessionDeletesNothing()
    {
        var kira = await _data.Characters.SignedInAsync();
        var vex = await _data.Characters.SignedInAsync("Vex", "vex");
        var (datapad, fileId) = await WithFileAsync();

        using var response = await DeleteFileAsync(vex, await _data.OpeningIdAsync(kira), datapad, fileId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Gone, "errors.datapadNoLongerWorks"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ReadWriteDatapadOffersDeleteOnWhatIsOpen()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, _) = await _data.Datapads.FolderAsync(await _data.ReadWriteAsync());
        await _data.Datapads.FolderAsync(datapad, "Vault", encryptionLevel: 2);

        var opened = await _data.OpenedAsync(kira);

        Assert.Equal([true, false], opened.Entities().Select(HasActions));
    }

    [Fact]
    public async Task ReadOnlyDatapadOffersNoDelete()
    {
        var kira = await _data.Characters.SignedInAsync();
        await _data.Datapads.FolderAsync(await _data.DatapadAsync());

        var opened = await _data.OpenedAsync(kira);

        Assert.Equal((false, false),
            (opened.Property("isReadWrite").GetBoolean(), opened.Entities().Any(HasActions)));
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task OpenFileOffersDeleteOnlyOnAReadWriteDatapad(bool isReadWrite, bool isOffered)
    {
        var kira = await _data.Characters.SignedInAsync();
        var (_, fileId) = await _data.Datapads.FileAsync(
            isReadWrite ? await _data.ReadWriteAsync() : await _data.DatapadAsync(), DatapadTestData.File());

        var file = await ReadAsync(await _data.Characters.SendAsync(kira, HttpMethod.Get,
            FilePath(await _data.OpeningIdAsync(kira), fileId)));

        Assert.Equal(isOffered, file.Root.GetProperty("actions").EnumerateArray()
            .Any(action => action.GetProperty("name").GetString() == "delete-datapad-file"));
    }

    [Fact]
    public async Task HackingLogTellsWhoDeletedWhat()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, fileId) = await WithFileAsync();
        (await DeleteFileAsync(kira, await _data.OpeningIdAsync(kira), datapad, fileId)).Dispose();

        var entry = Assert.Single(await _log.EntriesAsync());

        Assert.Equal(
            (HackingLogEntryKind.ItemDeleted, HackingTarget.DatapadFile, "Memo", "Kira", "Terminal of Kira", null),
            (entry.Kind, entry.Target, entry.TargetName, entry.Character?.Name, entry.DeviceName, entry.AdministratorName));
    }

    [Fact]
    public async Task HackingLogDoesNotHoldTheTextOfADeletedFile()
    {
        var kira = await _data.Characters.SignedInAsync();
        var (datapad, fileId) = await _data.Datapads.FileAsync(await _data.ReadWriteAsync(), DatapadTestData.File(body: "Meet at dawn."));
        (await DeleteFileAsync(kira, await _data.OpeningIdAsync(kira), datapad, fileId)).Dispose();

        await _log.AssertHoldsNoneOfAsync("Meet at dawn", Code);
    }

    private static bool HasActions(JsonElement entity) =>
        entity.TryGetProperty("actions", out var actions) && actions.ValueKind == JsonValueKind.Array;

    private async Task<(DatapadDetails Datapad, Guid FileId)> WithFileAsync() =>
        await _data.Datapads.FileAsync(await _data.ReadWriteAsync(), DatapadTestData.File());

    private async Task<DatapadDetails> CurrentAsync(DatapadDetails datapad) =>
        (await _data.Datapads.Datapads.GetDatapadAsync(datapad.DatapadId, DatapadTestData.Token))!;

    private Task<HttpResponseMessage> DeleteFileAsync(SignedInCharacter character, Guid openingId, DatapadDetails datapad,
        Guid fileId, Guid? requestId = null) =>
        _data.Characters.SendAsync(character, HttpMethod.Delete, FilePath(openingId, fileId),
            new { requestId = requestId ?? Guid.NewGuid(), version = DatapadTestData.FileOf(datapad, fileId).Version });

    private Task<HttpResponseMessage> DeleteFolderAsync(SignedInCharacter character, Guid openingId, DatapadDetails datapad,
        Guid folderId) =>
        _data.Characters.SendAsync(character, HttpMethod.Delete, FolderPath(openingId, folderId),
            new { requestId = Guid.NewGuid(), version = DatapadTestData.FolderOf(datapad, folderId).Version });

    private Task<HttpResponseMessage> DeleteWithWrongVersionAsync(SignedInCharacter character, string itemPath) =>
        _data.Characters.SendAsync(character, HttpMethod.Delete, itemPath, new { requestId = Guid.NewGuid(), version = 99 });

    private static string FolderPath(Guid openingId, Guid folderId) => $"{OpeningPath(openingId)}/folders/{folderId:D}";

    private Task<HttpResponseMessage> CloseAsync(SignedInCharacter character, Guid requestId) =>
        _data.Characters.SendAsync(character, HttpMethod.Post, $"{ReaderPath}/closed-requests", new { requestId });
}
