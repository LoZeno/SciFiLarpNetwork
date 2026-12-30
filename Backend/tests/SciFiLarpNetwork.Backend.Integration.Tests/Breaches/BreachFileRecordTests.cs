using System.Net;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>Copies of stolen files, and what the hacking log keeps of openings and copies (WEBFORM-11).</summary>
[Collection("Breaches database")]
public sealed class BreachFileRecordTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly BreachFileTestData _data = new(factory);
    private readonly DatapadReaderTestData _datapads = new(factory);
    private readonly HackingLogTestData _log = new(factory);

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        await _data.StartAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task HackedFileIsCopiedWithoutItsLevel()
    {
        var file = await _data.FileAsync(level: 2);
        await _data.OpenStorageAsync();
        await _data.HackFileAsync(file);
        var datapad = await ChosenAsync();
        await CopiedAsync(file);

        var copy = Assert.Single((await StoredAsync(datapad)).Files);
        Assert.Equal(("Memo", 0), (copy.Title, copy.EncryptionLevel));
    }

    [Fact]
    public async Task CopyKeepsItsPicture()
    {
        var (file, picture) = await _data.FileWithPictureAsync();
        await _data.OpenStorageAsync();
        var datapad = await ChosenAsync();
        await CopiedAsync(file);

        var copyId = Assert.Single((await StoredAsync(datapad)).Files).FileId;
        var copy = await _datapads.Datapads.Tree.GetFileAsync(datapad.DatapadId, copyId, DatapadTestData.Token);
        Assert.Equal([picture], copy!.Media.Select(media => media.MediaId));
    }

    [Fact]
    public async Task CopySentAgainIsRecordedOnce()
    {
        var file = await _data.FileAsync();
        await _data.OpenStorageAsync();
        await ChosenAsync();
        var requestId = Guid.NewGuid();
        await CopiedAsync(file, requestId);
        await CopiedAsync(file, requestId);

        Assert.Single((await _data.EventsAsync()).OfType<BreachItemCopied>());
    }

    [Fact]
    public async Task LockedFileIsNotCopied()
    {
        var file = await _data.FileAsync(level: 2);
        await _data.OpenStorageAsync();
        await ChosenAsync();

        Assert.Equal(HttpStatusCode.NotFound, await CopyStatusAsync(file));
    }

    [Fact]
    public async Task FolderIsNotCopied()
    {
        var folder = await _data.FolderAsync();
        await _data.OpenStorageAsync();
        await ChosenAsync();

        Assert.Equal(HttpStatusCode.NotFound, await CopyStatusAsync(folder));
    }

    [Fact]
    public async Task FileOfARaisedStorageIsNotCopied()
    {
        var file = await _data.FileAsync();
        await _data.OpenStorageAsync(level: 1);
        await ChosenAsync();
        await _data.SetStorageLevelAsync(2);

        Assert.Equal(HttpStatusCode.NotFound, await CopyStatusAsync(file));
    }

    [Fact]
    public async Task CopyMadeWhileTheBreachEndsIsRefused()
    {
        var file = await _data.FileAsync();
        await _data.OpenStorageAsync();
        await ChosenAsync();
        factory.NextCommit.ArmBeforeSaveOf<BreachItemCopied>(() => _data.Nodes.Breaches.LeaveAsync(_data.Hacker));

        Assert.Equal(HttpStatusCode.Unauthorized, await CopyStatusAsync(file));
    }

    [Fact]
    public async Task HackingLogTellsWhichFileWasCopiedToWhichDatapad()
    {
        var file = await _data.FileAsync();
        await _data.OpenStorageAsync();
        var datapad = await ChosenAsync();
        await CopiedAsync(file);

        var entry = Assert.Single((await _log.PageAsync(new HackingLogQuery(AllEvents: true, DatapadId: datapad.DatapadId)))
            .Entries);
        Assert.Equal((HackingLogEntryKind.ItemCopied, HackingTarget.PersonalFile, await TargetNameAsync("Memo"), "Kira"),
            (entry.Kind, entry.Target, entry.TargetName, entry.Character?.Name));
    }

    [Fact]
    public async Task HackingLogTellsWhichFileWasHacked()
    {
        var file = await _data.FileAsync(level: 2);
        await _data.OpenStorageAsync();
        await _data.HackFileAsync(file);
        await _data.OpenedAsync(file);

        var entry = Assert.Single(await OpeningsAsync(HackingTarget.PersonalFile));
        Assert.Equal((await TargetNameAsync("Memo"), 2, true),
            (entry.TargetName, entry.Difficulty, entry.ChallengeId is not null));
    }

    [Fact]
    public async Task HackingLogTellsWhichFolderWasHacked()
    {
        var folder = await _data.FolderAsync(level: 2);
        await _data.OpenStorageAsync();
        await _data.HackFolderAsync(folder);

        Assert.Equal([await TargetNameAsync("Notes")],
            (await OpeningsAsync(HackingTarget.PersonalFolder)).Select(entry => entry.TargetName));
    }

    [Fact]
    public async Task FileReadTwiceIsRecordedOnce()
    {
        var file = await _data.FileAsync();
        await _data.OpenStorageAsync();
        await _data.OpenedAsync(file);
        await _data.OpenedAsync(file);

        Assert.Single(await OpeningsAsync(HackingTarget.PersonalFile));
    }

    [Fact]
    public async Task ChallengeOfAnOpenFileRecordsNothing()
    {
        var file = await _data.FileAsync(level: 1);
        await _data.OpenStorageAsync();
        await _data.HackFileAsync(file);
        (await _data.Nodes.Breaches.Challenges.StartAsync(_data.Hacker, file, target: "personalFile")).Dispose();

        Assert.Single((await _data.EventsAsync()).OfType<BreachItemOpened>());
    }

    [Fact]
    public async Task HackingLogHoldsNoText()
    {
        var file = await _data.FileAsync(body: "Hold the dock.");
        await _data.OpenStorageAsync();
        await ChosenAsync();
        await _data.OpenedAsync(file);
        await CopiedAsync(file);

        await _log.AssertHoldsNoneOfAsync("Hold the dock.", DatapadReaderTestData.Code);
    }

    private async Task<DatapadDetails> ChosenAsync()
    {
        var datapad = await _datapads.ReadWriteAsync();
        await _data.ChooseDatapadAsync(DatapadReaderTestData.Code);
        return datapad;
    }

    private async Task CopiedAsync(Guid fileId, Guid? requestId = null)
    {
        using var response = await _data.SendCopyAsync(fileId, requestId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<HttpStatusCode> CopyStatusAsync(Guid fileId)
    {
        using var response = await _data.SendCopyAsync(fileId);
        return response.StatusCode;
    }

    private async Task<DatapadDetails> StoredAsync(DatapadDetails datapad) =>
        (await _datapads.Datapads.Datapads.GetDatapadAsync(datapad.DatapadId, DatapadTestData.Token))!;

    private async Task<string> TargetNameAsync(string itemName) =>
        $"{itemName} · #{await _data.NodeIdAsync():D}@enemy (Mira Sol)";

    private async Task<IEnumerable<HackingLogEntry>> OpeningsAsync(HackingTarget target) =>
        (await _log.EntriesAsync()).Where(entry => entry.Kind == HackingLogEntryKind.TargetOpened && entry.Target == target);
}
