using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;
using static SciFiLarpNetwork.Backend.Tests.Integration.Datapads.DatapadHackingTestData;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary>What a won or lost challenge against a datapad, or something in it, opens over HTTP (SPEC-37).</summary>
[Collection("DatapadHacking database")]
public sealed class DatapadHackingApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot NotFound = new(HttpStatusCode.NotFound, "errors.notFound");

    private readonly DatapadHackingTestData _data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task HackedDatapadOpensWhatHasNoHigherLevel(int folderLevel)
    {
        var kira = await _data.HackerOfAsync(await _data.DatapadAsync(3, folderLevel));

        Assert.Equal(["Vault", "Secret plan"], await _data.OpenItemsAsync(kira));
    }

    [Fact]
    public async Task HackedDatapadLeavesAHigherFolderLocked()
    {
        var kira = await _data.HackerOfAsync(await _data.DatapadAsync(1, folderLevel: 2));

        Assert.Equal([("Vault", true)], DatapadReaderTestData.ItemsOf(await _data.Reader.OpenedAsync(kira)));
    }

    [Fact]
    public async Task HackedFolderOpensUpToTheNextGate()
    {
        var datapad = await _data.DatapadAsync(0, folderLevel: 1, fileLevel: 2);
        var kira = await _data.Challenges.HackerAsync();
        await _data.OpenedAsync(kira);

        await _data.HackAsync(kira, FolderTarget, datapad.FolderId);

        Assert.Equal([("Vault", false), ("Secret plan", true)],
            DatapadReaderTestData.ItemsOf(await _data.Reader.OpenedAsync(kira)));
    }

    [Fact]
    public async Task HackedFileCanBeRead()
    {
        var datapad = await _data.DatapadAsync(0, fileLevel: 1);
        var kira = await _data.Challenges.HackerAsync();
        await _data.OpenedAsync(kira);

        await _data.HackAsync(kira, FileTarget, datapad.FileId);

        Assert.Equal(HttpStatusCode.OK, await _data.ReadFileAsync(kira, datapad));
    }

    [Fact]
    public async Task HackedFileCanBeSavedToTheStorage()
    {
        var datapad = await _data.DatapadAsync(1);
        var kira = await _data.HackerOfAsync(datapad);

        using var response = await _data.Reader.SaveAsync(kira, await _data.Reader.OpeningIdAsync(kira), datapad.FileId);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task ChallengeIsPlayedAtTheLevelOfTheItem()
    {
        var datapad = await _data.DatapadAsync(0, folderLevel: 5);
        var kira = await _data.Challenges.HackerAsync();
        await _data.OpenedAsync(kira);

        var challenge = await _data.Challenges.StartedAsync(kira, datapad.FolderId, target: FolderTarget);

        Assert.Equal(9, challenge.RequiredHits);
    }

    [Fact]
    public async Task PlugOpensADatapad()
    {
        var datapad = await _data.DatapadAsync(1);
        var plug = await new HackingPlugTestData(factory).CreateAsync();
        var kira = await _data.Challenges.HackerAsync();
        await _data.OpenedAsync(kira);

        await _data.HackAsync(kira, DatapadTarget, datapad.DatapadId, plug.Code);

        Assert.Equal(["Vault", "Secret plan"], await _data.OpenItemsAsync(kira));
    }

    [Fact]
    public async Task OpenItemNeedsNoSecondChallenge()
    {
        var datapad = await _data.DatapadAsync(1);
        var kira = await _data.HackerOfAsync(datapad);

        using var response = await _data.Challenges.StartAsync(kira, datapad.DatapadId, target: DatapadTarget);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task ItemInsideALockedDatapadCannotBeHacked()
    {
        var datapad = await _data.DatapadAsync(1, folderLevel: 2);
        var kira = await _data.Challenges.HackerAsync();
        await _data.OpenedAsync(kira);

        using var response = await _data.Challenges.StartAsync(kira, datapad.FolderId, target: FolderTarget);

        Assert.Equal(NotFound, await ErrorAsync(response));
    }

    [Fact]
    public async Task DatapadThatTheSessionNeverOpenedCannotBeHacked()
    {
        var datapad = await _data.DatapadAsync(1);

        using var response = await _data.Challenges.StartAsync(
            await _data.Challenges.HackerAsync(), datapad.DatapadId, target: DatapadTarget);

        Assert.Equal(NotFound, await ErrorAsync(response));
    }

    [Fact]
    public async Task DatapadOpenedWithAnOldAccessCodeCannotBeHacked()
    {
        var datapad = await _data.Reader.DatapadAsync(1);
        var kira = await _data.Challenges.HackerAsync();
        await _data.OpenedAsync(kira);
        await _data.Reader.ChangeAsync(datapad, "NEW456", 1);

        using var response = await _data.Challenges.StartAsync(kira, datapad.DatapadId, target: DatapadTarget);

        Assert.Equal(NotFound, await ErrorAsync(response));
    }

    [Fact]
    public async Task FileIsNotFoundAsAFolder()
    {
        var datapad = await _data.DatapadAsync(0, fileLevel: 1);
        var kira = await _data.Challenges.HackerAsync();
        await _data.OpenedAsync(kira);

        using var response = await _data.Challenges.StartAsync(kira, datapad.FileId, target: FolderTarget);

        Assert.Equal(NotFound, await ErrorAsync(response));
    }

    [Fact]
    public async Task ArchivedDatapadCanBeHacked()
    {
        var datapad = await _data.DatapadAsync(1);
        await _data.Reader.Datapads.Datapads.ArchiveDatapadAsync(datapad.DatapadId, DatapadTestData.Token);

        var kira = await _data.HackerOfAsync(datapad);

        Assert.Equal(["Vault", "Secret plan"], await _data.OpenItemsAsync(kira));
    }

    [Fact]
    public async Task FailureOpensNothing()
    {
        var datapad = await _data.DatapadAsync(1);
        var kira = await GaveUpAsync(datapad);

        Assert.Empty(await _data.OpenItemsAsync(kira));
    }

    [Fact]
    public async Task ChallengeOutOfTimeOpensNothing()
    {
        var datapad = await _data.DatapadAsync(1);
        var kira = await _data.Challenges.HackerAsync();
        await _data.OpenedAsync(kira);
        var challenge = await _data.Challenges.StartedAsync(kira, datapad.DatapadId, target: DatapadTarget);
        factory.Clock.Advance(TimeSpan.FromMinutes(5));

        (await _data.Challenges.SendKeysAsync(kira, challenge, 1, "!")).Dispose();

        Assert.Empty(await _data.OpenItemsAsync(kira));
    }

    [Fact]
    public async Task FailureStartsTheCooldownOfTheSameDatapad()
    {
        var datapad = await _data.DatapadAsync(1);
        var kira = await GaveUpAsync(datapad);

        using var response = await _data.Challenges.StartAsync(kira, datapad.DatapadId, target: DatapadTarget);

        Assert.Equal("errors.challengeCooldown", (await ErrorAsync(response)).Code);
    }

    [Fact]
    public async Task FailureLeavesAnotherItemFreeToTry()
    {
        var datapad = await _data.DatapadAsync(0, folderLevel: 1);
        var (_, otherId) = await _data.Reader.Datapads.FolderAsync(
            (await _data.Reader.Datapads.Datapads.GetDatapadAsync(datapad.DatapadId, DatapadTestData.Token))!, "Other",
            encryptionLevel: 1);
        var kira = await _data.Challenges.HackerAsync();
        await _data.OpenedAsync(kira);
        (await _data.Challenges.GiveUpAsync(kira,
            await _data.Challenges.StartedAsync(kira, datapad.FolderId, target: FolderTarget))).Dispose();

        using var response = await _data.Challenges.StartAsync(kira, otherId, target: FolderTarget);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task DatapadRaisedDuringTheChallengeStaysLocked()
    {
        var datapad = await _data.DatapadAsync(1);
        var kira = await _data.Challenges.HackerAsync();
        await _data.OpenedAsync(kira);
        var challenge = await _data.Challenges.StartedAsync(kira, datapad.DatapadId, target: DatapadTarget);
        await _data.ChangeDifficultyAsync(datapad, 2);

        using var response = await _data.Challenges.WinAsync(kira, challenge);

        Assert.Equal("errors.challengeTargetChanged", (await ErrorAsync(response)).Code);
    }

    [Fact]
    public async Task SuccessOpensNothingForAnotherCharacter()
    {
        await _data.HackerOfAsync(await _data.DatapadAsync(1));

        Assert.Empty(await _data.OpenItemsAsync(await _data.Challenges.HackerAsync("Vex")));
    }

    [Fact]
    public async Task SuccessCountsOnASecondDeviceAndInANewSession()
    {
        var kira = await _data.HackerOfAsync(await _data.DatapadAsync(1));

        var elsewhere = await _data.Characters.SignedInAgainAsync(kira);

        Assert.Equal(["Vault", "Secret plan"], await _data.OpenItemsAsync(elsewhere));
    }

    [Fact]
    public async Task SuccessCountsForEveryCardOfTheDatapad()
    {
        var datapad = await _data.Reader.DatapadAsync(1);
        await _data.Reader.Datapads.FileAsync(datapad, DatapadTestData.File());
        var card = await _data.Reader.CardAsync(datapad);
        var kira = await _data.HackerOfAsync(new HackableDatapad(datapad.DatapadId, Guid.Empty, Guid.Empty));

        Assert.Equal([("Memo", false)], DatapadReaderTestData.ItemsOf(await _data.Reader.OpenedAsync(kira, card.QrCode)));
    }

    [Fact]
    public async Task SuccessEndsWithTheGameDay()
    {
        var kira = await _data.HackerOfAsync(await _data.DatapadAsync(1));
        _data.Characters.EndGameDay();

        Assert.Empty(await _data.OpenItemsAsync(await _data.Characters.SignedInAgainAsync(kira)));
    }

    [Fact]
    public async Task RaisedFileCloses()
    {
        var datapad = await _data.DatapadAsync(0, fileLevel: 1);
        var kira = await _data.Challenges.HackerAsync();
        await _data.OpenedAsync(kira);
        await _data.HackAsync(kira, FileTarget, datapad.FileId);
        await _data.ChangeFileAsync(datapad, 2);

        Assert.Equal(HttpStatusCode.NotFound, await _data.ReadFileAsync(kira, datapad));
    }

    [Fact]
    public async Task RaisedFolderCloses()
    {
        var datapad = await _data.DatapadAsync(1);
        var kira = await _data.HackerOfAsync(datapad);

        await _data.ChangeFolderAsync(datapad, 2);

        Assert.Equal([("Vault", true)], DatapadReaderTestData.ItemsOf(await _data.Reader.OpenedAsync(kira)));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task DatapadSavedBeforeTheHistoryHasItsLocks(int difficulty, bool isOpen)
    {
        await _data.OldDatapadAsync(difficulty);
        var kira = await _data.Challenges.HackerAsync();

        Assert.Equal(isOpen, (await _data.OpenItemsAsync(kira)).Contains("Secret plan"));
    }

    [Fact]
    public async Task DatapadSavedBeforeTheHistoryOpensUpToTheNextGateWhenHacked()
    {
        var kira = await _data.HackerOfAsync(await _data.OldDatapadAsync(1, folderLevel: 2));

        Assert.Equal([("Vault", true)], DatapadReaderTestData.ItemsOf(await _data.Reader.OpenedAsync(kira)));
    }

    [Fact]
    public async Task DatapadSavedBeforeTheHistoryKeepsWhatWasHackedWhenAFileIsRenamed()
    {
        var datapad = await _data.OldDatapadAsync(1);
        var kira = await _data.HackerOfAsync(datapad);

        await _data.ChangeFileAsync(datapad, 0, title: "New plan");

        Assert.Equal(["Vault", "New plan"], await _data.OpenItemsAsync(kira));
    }

    [Fact]
    public async Task DatapadSavedBeforeTheHistoryClosesARaisedFolder()
    {
        var datapad = await _data.OldDatapadAsync(1);
        var kira = await _data.HackerOfAsync(datapad);

        await _data.ChangeFolderAsync(datapad, 2);

        Assert.Equal([("Vault", true)], DatapadReaderTestData.ItemsOf(await _data.Reader.OpenedAsync(kira)));
    }

    [Fact]
    public async Task MovedFileCloses()
    {
        var datapad = await _data.DatapadAsync(0, fileLevel: 1);
        var kira = await _data.Challenges.HackerAsync();
        await _data.OpenedAsync(kira);
        await _data.HackAsync(kira, FileTarget, datapad.FileId);
        await _data.ChangeFileAsync(datapad, 1, toTheTop: true);

        Assert.Equal(HttpStatusCode.NotFound, await _data.ReadFileAsync(kira, datapad));
    }

    [Fact]
    public async Task RenamedFileStaysOpen()
    {
        var datapad = await _data.DatapadAsync(0, fileLevel: 1);
        var kira = await _data.Challenges.HackerAsync();
        await _data.OpenedAsync(kira);
        await _data.HackAsync(kira, FileTarget, datapad.FileId);
        await _data.ChangeFileAsync(datapad, 1, title: "New plan");

        Assert.Equal(HttpStatusCode.OK, await _data.ReadFileAsync(kira, datapad));
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "/saved-copies")]
    public async Task HackedFileWaitsWhileTheDatapadIsLockedAgain(string method, string path)
    {
        var (datapad, kira) = await HackedPadAndFileThenRaisedAsync();
        var address = DatapadReaderTestData.FilePath(await _data.Reader.OpeningIdAsync(kira), datapad.FileId) + path;

        using var response = await _data.Characters.SendAsync(kira, HttpMethod.Parse(method), address,
            method == "POST" ? new { requestId = Guid.NewGuid() } : null);

        Assert.Equal(NotFound, await ErrorAsync(response));
    }

    [Fact]
    public async Task WaitingFileNeedsNoHackOfItsOwnOnceTheDatapadIsHackedAgain()
    {
        var (datapad, kira) = await HackedPadAndFileThenRaisedAsync();

        await _data.HackAsync(kira, DatapadTarget, datapad.DatapadId);

        Assert.Equal(HttpStatusCode.OK, await _data.ReadFileAsync(kira, datapad));
    }

    [Fact]
    public async Task FolderStaysOpenWhenTheDatapadIsLowered()
    {
        var datapad = await _data.DatapadAsync(3, folderLevel: 2);
        var kira = await _data.HackerOfAsync(datapad);
        await _data.ChangeDifficultyAsync(datapad, 1);

        Assert.Equal(["Vault", "Secret plan"], await _data.OpenItemsAsync(kira));
    }

    [Fact]
    public async Task FolderIsAGateForWhoHacksTheLoweredDatapad()
    {
        var datapad = await _data.DatapadAsync(3, folderLevel: 2);
        await _data.ChangeDifficultyAsync(datapad, 1);
        var vex = await _data.HackerOfAsync(datapad, "Vex");

        var challenge = await _data.Challenges.StartedAsync(vex, datapad.FolderId, target: FolderTarget);

        Assert.Equal(6, challenge.RequiredHits);
    }

    [Fact]
    public async Task FileTellsThatOnlyAHackOpensIt()
    {
        var datapad = await _data.DatapadAsync(1);
        var kira = await _data.HackerOfAsync(datapad);

        var file = await FileAsync(kira, datapad);

        Assert.True(file.Property("isHacked").GetBoolean());
    }

    [Fact]
    public async Task UnprotectedFileIsNotHackedAndDecodesNothing()
    {
        var datapad = await _data.DatapadAsync(0);
        var kira = await _data.Challenges.HackerAsync();

        var file = await FileAsync(kira, datapad);

        Assert.Equal((false, "save-to-storage"),
            (file.Property("isHacked").GetBoolean(), string.Join(' ', file.ActionNames())));
    }

    [Fact]
    public async Task HackedFileDecodesTheFirstTime()
    {
        var datapad = await _data.DatapadAsync(1);
        var kira = await _data.HackerOfAsync(datapad);

        Assert.Contains("mark-decoded", (await FileAsync(kira, datapad)).ActionNames());
    }

    /// <summary>The web client refuses a whole answer with an action that has no title, and sends only JSON.</summary>
    [Fact]
    public async Task DecodingActionHasWhatTheWebClientNeedsToSendIt()
    {
        var datapad = await _data.DatapadAsync(1);
        var kira = await _data.HackerOfAsync(datapad);

        var action = (await FileAsync(kira, datapad)).Root.GetProperty("actions").EnumerateArray()
            .Single(candidate => candidate.GetProperty("name").GetString() == "mark-decoded");

        Assert.Equal(("Mark as decoded", "application/json"),
            (Text(action, "title"), Text(action, "type")));

        static string? Text(JsonElement action, string name) =>
            action.TryGetProperty(name, out var value) ? value.GetString() : null;
    }

    [Fact]
    public async Task DecodedFileNeverDecodesAgainOnAnyDevice()
    {
        var datapad = await _data.DatapadAsync(1);
        var kira = await _data.HackerOfAsync(datapad);
        using var marked = await MarkDecodedAsync(kira, datapad);

        var file = await FileAsync(await _data.Characters.SignedInAgainAsync(kira), datapad);

        Assert.Equal((HttpStatusCode.NoContent, false),
            (marked.StatusCode, file.ActionNames().Contains("mark-decoded")));
    }

    [Fact]
    public async Task LockedFileCannotBeMarkedAsDecoded()
    {
        var datapad = await _data.DatapadAsync(1);

        using var response = await MarkDecodedAsync(await _data.Challenges.HackerAsync(), datapad);

        Assert.Equal(NotFound, await ErrorAsync(response));
    }

    private async Task<Contacts.SignedInCharacter> GaveUpAsync(HackableDatapad datapad)
    {
        var kira = await _data.Challenges.HackerAsync();
        await _data.OpenedAsync(kira);
        (await _data.Challenges.GiveUpAsync(kira,
            await _data.Challenges.StartedAsync(kira, datapad.DatapadId, target: DatapadTarget))).Dispose();
        return kira;
    }

    /// <summary>The example of SPEC-37: a level 3 datapad with a level 5 file, both hacked, and then raised to 4.</summary>
    private async Task<(HackableDatapad Datapad, Contacts.SignedInCharacter Kira)> HackedPadAndFileThenRaisedAsync()
    {
        var datapad = await _data.DatapadAsync(3, fileLevel: 5);
        var kira = await _data.HackerOfAsync(datapad);
        await _data.HackAsync(kira, FileTarget, datapad.FileId);
        await _data.ChangeDifficultyAsync(datapad, 4);
        return (datapad, kira);
    }

    private async Task<SirenDocument> FileAsync(Contacts.SignedInCharacter character, HackableDatapad datapad) =>
        await ReadAsync(await _data.Characters.SendAsync(character, HttpMethod.Get,
            DatapadReaderTestData.FilePath(await _data.Reader.OpeningIdAsync(character), datapad.FileId)));

    private async Task<HttpResponseMessage> MarkDecodedAsync(Contacts.SignedInCharacter character, HackableDatapad datapad) =>
        await _data.Characters.SendAsync(character, HttpMethod.Post,
            $"{DatapadReaderTestData.FilePath(await _data.Reader.OpeningIdAsync(character), datapad.FileId)}/decoding");
}
