using System.Net;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using static SciFiLarpNetwork.Backend.Tests.Integration.Datapads.DatapadHackingTestData;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary>Who can read what a character encrypted on a datapad, and until when (SPEC-67).</summary>
[Collection("DatapadHacking database")]
public sealed class DatapadEncryptionAccessTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly string[] Everything = ["Vault", "Secret plan"];

    private readonly DatapadEncryptionTestData _data = new(factory);

    private DatapadHackingTestData Hacking => _data.Hacking;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task HackByAColleagueOpensNothingToEncrypt()
    {
        var datapad = await _data.DatapadAsync(1);
        await Hacking.HackerOfAsync(datapad);
        var vex = await _data.HelperAsync();

        Assert.True((await _data.OpenedAsync(vex)).Property("isProtected").GetBoolean());
    }

    [Fact]
    public async Task EncryptingCharacterStillReadsOnASecondDeviceTheNextGameDay()
    {
        var vex = await _data.HelperAsync();
        await _data.EncryptedAsync(vex, (await _data.DatapadAsync()).DatapadId, 4);
        Hacking.Characters.EndGameDay();

        Assert.Equal(Everything, await Hacking.OpenItemsAsync(await Hacking.Characters.SignedInAgainAsync(vex)));
    }

    [Fact]
    public async Task CharacterWhoHadItOpenLosesItAtOnce()
    {
        var datapad = await _data.DatapadAsync();
        var kira = await Hacking.Challenges.HackerAsync();
        var openingId = await Hacking.Reader.OpeningIdAsync(kira);
        await _data.EncryptedAsync(await _data.HelperAsync(), datapad.FileId, 4);

        using var response = await Hacking.Characters.SendAsync(kira, HttpMethod.Get,
            DatapadReaderTestData.FilePath(openingId, datapad.FileId));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task FileHackedAndThenEncryptedIsReadTheNextGameDay()
    {
        var datapad = await _data.DatapadAsync(fileLevel: 1);
        var vex = await _data.HelperAsync(canHack: true);
        await Hacking.OpenedAsync(vex);
        await Hacking.HackAsync(vex, FileTarget, datapad.FileId);
        await _data.EncryptedAsync(vex, datapad.FileId, 2);
        Hacking.Characters.EndGameDay();

        Assert.Equal(HttpStatusCode.OK,
            await Hacking.ReadFileAsync(await Hacking.Characters.SignedInAgainAsync(vex), datapad));
    }

    [Fact]
    public async Task LockedFolderStaysLockedInADatapadEncryptedAboveIt()
    {
        var datapad = await _data.DatapadAsync(folderLevel: 3, fileLevel: 2);
        var vex = await _data.HelperAsync();

        await _data.EncryptedAsync(vex, datapad.DatapadId, 4);

        Assert.Equal([("Vault", true)], DatapadReaderTestData.ItemsOf(await _data.OpenedAsync(vex)));
    }

    [Fact]
    public async Task ThatFolderOpensByAChallengeAtItsOwnLevelWithTheLowerFileInIt()
    {
        var datapad = await _data.DatapadAsync(folderLevel: 3, fileLevel: 2);
        var vex = await _data.HelperAsync(canHack: true);
        await _data.EncryptedAsync(vex, datapad.DatapadId, 4);
        await Hacking.OpenedAsync(vex);

        await Hacking.HackAsync(vex, FolderTarget, datapad.FolderId);

        Assert.Equal(Everything, await Hacking.OpenItemsAsync(vex));
    }

    [Fact]
    public async Task FileLoweredToTheLevelOfAFolderHackedBeforeTheEncryptionOpensTheNextGameDay()
    {
        var datapad = await _data.DatapadAsync(folderLevel: 1, fileLevel: 3);
        var vex = await _data.HelperAsync(canHack: true);
        await Hacking.OpenedAsync(vex);
        await Hacking.HackAsync(vex, FolderTarget, datapad.FolderId);
        await _data.EncryptedAsync(vex, datapad.DatapadId, 4);
        await Hacking.ChangeFileAsync(datapad, 1);
        Hacking.Characters.EndGameDay();

        Assert.Equal(Everything, await Hacking.OpenItemsAsync(await Hacking.Characters.SignedInAgainAsync(vex)));
    }

    [Fact]
    public async Task ThatFolderIsOpenToAnotherCharacterWhoHacksTheDatapad()
    {
        var datapad = await _data.DatapadAsync(folderLevel: 3, fileLevel: 2);
        await _data.EncryptedAsync(await _data.HelperAsync(), datapad.DatapadId, 4);

        Assert.Equal(Everything, await Hacking.OpenItemsAsync(await Hacking.HackerOfAsync(datapad)));
    }

    [Theory]
    [InlineData(6, HttpStatusCode.NotFound)]
    [InlineData(3, HttpStatusCode.OK)]
    public async Task FileInAnEncryptedDatapadClosesWhenRaisedAboveIt(int level, HttpStatusCode answer)
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        await _data.EncryptedAsync(vex, datapad.DatapadId, 4);

        await Hacking.ChangeFileAsync(datapad, level);

        Assert.Equal(answer, await Hacking.ReadFileAsync(vex, datapad));
    }

    [Theory]
    [InlineData(4, false, HttpStatusCode.NotFound)]
    [InlineData(3, true, HttpStatusCode.NotFound)]
    [InlineData(2, false, HttpStatusCode.OK)]
    public async Task EncryptedFileClosesWhenRaisedOrMovedButNotWhenLowered(int level, bool toTheTop, HttpStatusCode answer)
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        await _data.EncryptedAsync(vex, datapad.FileId, 3);

        await Hacking.ChangeFileAsync(datapad, level, toTheTop);

        Assert.Equal(answer, await Hacking.ReadFileAsync(vex, datapad));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(5, false)]
    public async Task FileAddedLaterFollowsTheGateRule(int level, bool isOpen)
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        await _data.EncryptedAsync(vex, datapad.DatapadId, 4);

        await Hacking.Reader.Datapads.FileAsync(await Hacking.DetailsAsync(datapad),
            DatapadTestData.File(title: "New orders", encryptionLevel: level));

        Assert.Equal(isOpen, (await Hacking.OpenItemsAsync(vex)).Contains("New orders"));
    }

    [Theory]
    [InlineData(false, HttpStatusCode.OK)]
    [InlineData(true, HttpStatusCode.NotFound)]
    public async Task RestoredFileIsReadAgainOnlyInItsOwnFolder(bool isFolderGone, HttpStatusCode answer)
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        await _data.EncryptedAsync(vex, datapad.FileId, 3);
        await Hacking.RemoveFileAsync(datapad);
        if (isFolderGone)
        {
            await Hacking.RemoveFolderAsync(datapad);
        }

        await Hacking.RestoreFileAsync(datapad);

        Assert.Equal(answer, await Hacking.ReadFileAsync(vex, datapad));
    }

    [Fact]
    public async Task FileWaitsWhileAnotherCharactersEncryptionAboveItIsLocked()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await EncryptedByTwoAsync(datapad);

        Assert.Equal(HttpStatusCode.NotFound, await Hacking.ReadFileAsync(vex, datapad));
    }

    [Fact]
    public async Task WaitingFileNeedsNoHackOfItsOwn()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await EncryptedByTwoAsync(datapad);
        await Hacking.OpenedAsync(vex);

        await Hacking.HackAsync(vex, FolderTarget, datapad.FolderId);

        Assert.Equal(HttpStatusCode.OK, await Hacking.ReadFileAsync(vex, datapad));
    }

    [Fact]
    public async Task FileTheCharacterEncryptedDoesNotDecode()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        await _data.EncryptedAsync(vex, datapad.FileId, 3);

        var file = await ReadAsync(await Hacking.Characters.SendAsync(vex, HttpMethod.Get,
            DatapadReaderTestData.FilePath(await Hacking.Reader.OpeningIdAsync(vex), datapad.FileId)));

        Assert.DoesNotContain("mark-decoded", file.ActionNames());
    }

    /// <summary>Vex encrypts the file at level 3, then Nova the folder it is in at level 2.</summary>
    /// <returns>Vex, who can also hack.</returns>
    private async Task<SignedInCharacter> EncryptedByTwoAsync(HackableDatapad datapad)
    {
        var vex = await _data.HelperAsync(canHack: true);
        await _data.EncryptedAsync(vex, datapad.FileId, 3);
        await _data.EncryptedAsync(await _data.HelperAsync("Nova"), datapad.FolderId, 2);
        return vex;
    }
}
