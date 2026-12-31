using System.Net;
using System.Text;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>What a hacker sees and reads of an open Storage, and what its locks hold back (WEBFORM-11).</summary>
[Collection("Breaches database")]
public sealed class BreachFilesApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot Gone = new(HttpStatusCode.NotFound, "errors.breachFileGone");
    private static readonly ErrorSnapshot Locked = new(HttpStatusCode.Forbidden, "errors.breachFileLocked");
    private static readonly ErrorSnapshot StorageNotOpen = new(HttpStatusCode.Forbidden, "errors.nodeNotOpen");

    private readonly BreachFileTestData _data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        await _data.StartAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task OpenStorageListsItsFoldersAndFiles()
    {
        await _data.FileAsync(parentFolderId: await _data.FolderAsync());
        await _data.OpenStorageAsync();

        Assert.Equal([("Memo", false), ("Notes", false)], await _data.ItemsAsync());
    }

    [Fact]
    public async Task ClosedStorageListsNothing()
    {
        await _data.FileAsync();

        Assert.Equal(StorageNotOpen,
            await _data.Nodes.Breaches.RefusalAsync(_data.Hacker, HttpMethod.Get, await _data.FilesPathAsync()));
    }

    [Fact]
    public async Task FileOfAClosedStorageIsNotRead()
    {
        var file = await _data.FileAsync();

        Assert.Equal(StorageNotOpen, await _data.OpenRefusalAsync(file));
    }

    [Fact]
    public async Task InboxHasNoFiles()
    {
        var target = await _data.Nodes.TargetAsync(_data.Network.NetworkId, "mira", name: "Mira Two");
        var inbox = target.Inboxes.Single().InboxId;
        await _data.Nodes.OpenAsync(_data.Hacker, inbox);

        Assert.Equal(HttpStatusCode.NotFound,
            await _data.Nodes.Breaches.StatusAsync(_data.Hacker, $"{BreachNodeTestData.NodesPath}/{inbox:D}/files"));
    }

    [Fact]
    public async Task OnlyWhatIsAboveTheStorageLevelIsLocked()
    {
        await _data.FolderAsync("Folder 2", level: 2);
        await _data.FileAsync("File 4", level: 4);
        await _data.FolderAsync("Folder 5", level: 5);
        await _data.OpenStorageAsync(level: 3);

        Assert.Equal([("File 4", true), ("Folder 2", false), ("Folder 5", true)], await _data.ItemsAsync());
    }

    [Theory]
    [InlineData("File 4", 4)]
    [InlineData("Folder 5", 5)]
    public async Task LockIsAsHardAsItsOwnLevel(string name, int level)
    {
        await _data.Nodes.Breaches.Challenges.SaveSettingsAsync(
            HackingSettings.Default with { ShowLevelsToHackers = true });
        await _data.FileAsync("File 4", level: 4);
        await _data.FolderAsync("Folder 5", level: 5);
        await _data.OpenStorageAsync(level: 3);

        var item = (await _data.ListAsync()).Entities().Select(entity => entity.GetProperty("properties"))
            .Single(item => item.GetRawText().Contains(name, StringComparison.Ordinal));

        Assert.Equal(level, item.GetProperty("level").GetInt32());
    }

    [Fact]
    public async Task LocksSayNoLevelWhileTheSettingsHideThem()
    {
        await _data.FileAsync(level: 4);
        await _data.OpenStorageAsync();

        Assert.DoesNotContain("\"level\":4", (await _data.ListAsync()).Root.GetRawText());
    }

    [Fact]
    public async Task NamesInsideALockedFolderAreNotSent()
    {
        await _data.EncryptedFolderAsync(5, "Hidden memo");
        await _data.OpenStorageAsync(level: 3);

        Assert.DoesNotContain("Hidden memo", (await _data.ListAsync()).Root.GetRawText());
    }

    [Fact]
    public async Task FileInsideALockedFolderLooksGone()
    {
        var (_, file) = await _data.EncryptedFolderAsync(5);
        await _data.OpenStorageAsync(level: 3);

        Assert.Equal(Gone, await _data.OpenRefusalAsync(file));
    }

    [Fact]
    public async Task HackedFolderOpensTheUnprotectedFileInIt()
    {
        var (folder, file) = await _data.EncryptedFolderAsync(5);
        await _data.OpenStorageAsync(level: 3);
        await _data.HackFolderAsync(folder);

        Assert.True(await _data.IsReadableAsync(file));
    }

    [Fact]
    public async Task TextOfALockedFileIsNotSent()
    {
        var file = await _data.FileAsync(level: 4);
        await _data.OpenStorageAsync(level: 3);

        Assert.Equal(Locked, await _data.OpenRefusalAsync(file));
    }

    [Fact]
    public async Task HackedFileShowsItsText()
    {
        var file = await _data.FileAsync(level: 4, body: "Hold the dock.");
        await _data.OpenStorageAsync(level: 3);
        await _data.HackFileAsync(file);

        Assert.Contains("Hold the dock.", (await _data.OpenedAsync(file)).Root.GetRawText());
    }

    [Fact]
    public async Task PictureOfALockedFileIsNotNamed()
    {
        var (_, picture) = await _data.FileWithPictureAsync(level: 4);
        await _data.OpenStorageAsync();

        Assert.DoesNotContain(picture.ToString("D"), (await _data.ListAsync()).Root.GetRawText());
    }

    [Theory]
    [InlineData(0, HttpStatusCode.OK)]
    [InlineData(4, HttpStatusCode.NotFound)]
    public async Task OnlyThePictureOfAnOpenFileIsServed(int fileLevel, HttpStatusCode expected)
    {
        var (_, picture) = await _data.FileWithPictureAsync(fileLevel);
        await _data.OpenStorageAsync();

        Assert.Equal(expected, await _data.Nodes.Breaches.StatusAsync(_data.Hacker,
            $"{BreachTestData.BreachPath}/media/{picture:D}/content"));
    }

    [Fact]
    public async Task LoweredStorageKeepsItsFolderOpen()
    {
        await _data.FolderAsync(level: 2);
        await _data.OpenStorageAsync(level: 3);
        await _data.SetStorageLevelAsync(1);

        Assert.Equal([("Notes", false)], await _data.ItemsAsync());
    }

    [Fact]
    public async Task StorageLoweredBeforeItWasHackedLocksTheHarderFolder()
    {
        await _data.FolderAsync(level: 2);
        await _data.SetStorageLevelAsync(3);
        await _data.OpenStorageAsync(level: 1);

        Assert.Equal([("Notes", true)], await _data.ItemsAsync());
    }

    [Fact]
    public async Task StorageSavedBeforeLevelChangesWereKeptHasItsLocks()
    {
        await _data.FileAsync("File 4", level: 4);
        await _data.FolderAsync("Folder 2", level: 2);
        await _data.SetStorageLevelAsync(3);
        await _data.ForgetLevelChangesAsync();
        await _data.HackStorageAsync();

        Assert.Equal([("File 4", true), ("Folder 2", false)], await _data.ItemsAsync());
    }

    [Fact]
    public async Task RaisedStorageClosesAnOpenedFile()
    {
        var file = await _data.FileAsync(level: 4);
        await _data.OpenStorageAsync(level: 3);
        await _data.HackFileAsync(file);
        await _data.SetStorageLevelAsync(5);

        Assert.Equal(StorageNotOpen, await _data.OpenRefusalAsync(file));
    }

    [Fact]
    public async Task StorageHackedAgainNeedsNoSecondHackOfTheFile()
    {
        var file = await _data.FileAsync(level: 6);
        await _data.OpenStorageAsync(level: 3);
        await _data.HackFileAsync(file);
        await _data.SetStorageLevelAsync(5);
        await _data.HackStorageAsync();

        Assert.True(await _data.IsReadableAsync(file));
    }

    [Fact]
    public async Task FileEncryptedHigherLocksAgain()
    {
        var file = await _data.FileAsync(level: 1);
        await _data.OpenStorageAsync();
        await _data.HackFileAsync(file);
        await _data.EncryptAsync(file, 2);

        Assert.Equal(Locked, await _data.OpenRefusalAsync(file));
    }

    [Fact]
    public async Task FileMovedIntoALockedFolderLooksGone()
    {
        var folder = await _data.FolderAsync(level: 2);
        var file = await _data.Storages.FileAsync(_data.Owner);
        await _data.OpenStorageAsync();
        await _data.MoveAsync(file.ItemId, folder);

        Assert.Equal(Gone, await _data.OpenRefusalAsync(file.ItemId));
    }

    [Fact]
    public async Task RemovedFileIsGone()
    {
        await _data.FolderAsync();
        var file = await _data.Storages.FileAsync(_data.Owner);
        await _data.OpenStorageAsync();
        await _data.Storages.Commands.RemoveAsync(_data.Owner, StorageAction.RemoveFile, Guid.NewGuid(), file.ItemId,
            file.Version, Token);

        Assert.Equal(Gone, await _data.OpenRefusalAsync(file.ItemId));
    }

    [Fact]
    public async Task StorageOfTheSameCharacterOnAnotherNetworkIsNotReached()
    {
        await _data.FileAsync();
        await _data.OpenStorageAsync();
        var elsewhere = _data.Owner with { NetworkId = _data.Nodes.Breaches.Characters.NetworkId };
        var file = await _data.Storages.FileAsync(elsewhere, "Home memo");

        Assert.Equal(Gone, await _data.OpenRefusalAsync(file.ItemId));
    }

    [Fact]
    public async Task ChallengeOfAFileInAClosedStorageHasNoTarget()
    {
        var file = await _data.FileAsync(level: 1);
        using var response = await _data.Nodes.Breaches.Challenges.StartAsync(_data.Hacker, file, target: "personalFile");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task FailureMakesOnlyThatFileWait()
    {
        var first = await _data.FileAsync("First", level: 1);
        var second = await _data.FileAsync("Second", level: 1);
        await _data.OpenStorageAsync();
        var challenges = _data.Nodes.Breaches.Challenges;
        (await challenges.GiveUpAsync(_data.Hacker, await challenges.StartedAsync(_data.Hacker, first, target: "personalFile")))
            .Dispose();
        await _data.HackFileAsync(second);

        Assert.True(await _data.IsReadableAsync(second));
    }

    [Fact]
    public async Task HackedFileDecodesUntilItWasShown()
    {
        var file = await _data.FileAsync(level: 1);
        await _data.OpenStorageAsync();
        await _data.HackFileAsync(file);
        var before = IsDecoding(await _data.OpenedAsync(file));
        using var marked = await _data.Nodes.Breaches.SendAsync(_data.Hacker, HttpMethod.Post,
            $"{await _data.FilePathAsync(file)}/decoding");

        Assert.Equal((true, false), (before, IsDecoding(await _data.OpenedAsync(file))));
    }

    [Fact]
    public void BreachStoredBeforeMessagesDecodedKeepsItsDecodedFiles()
    {
        var file = Guid.NewGuid();
        using var stored = new MemoryStream(Encoding.UTF8.GetBytes($$"""{"DecodedFileIds":["{{file:D}}"]}"""));

        Assert.Equal([file],
            _data.Nodes.Storages.Store.Options.Serializer().FromJson<BreachDocument>(stored).DecodedItemIds);
    }

    [Fact]
    public async Task FileThatNeededNoChallengeDoesNotDecode()
    {
        var file = await _data.FileAsync();
        await _data.OpenStorageAsync();

        Assert.False(IsDecoding(await _data.OpenedAsync(file)));
    }

    [Fact]
    public async Task OwnersStorageIsUnchangedAfterABreach()
    {
        var file = await _data.FileAsync(level: 1);
        var before = await _data.Storages.TreeAsync(_data.Owner);
        await _data.OpenStorageAsync();
        await _data.HackFileAsync(file);
        await _data.OpenedAsync(file);

        Assert.Equivalent(before, await _data.Storages.TreeAsync(_data.Owner), strict: true);
    }

    private static bool IsDecoding(SirenDocument file) =>
        file.Root.GetProperty("actions").EnumerateArray()
            .Any(action => action.GetProperty("name").GetString() == "mark-decoded");
}
