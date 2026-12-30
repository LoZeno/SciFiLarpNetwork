using System.Net;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;
using static SciFiLarpNetwork.Backend.Tests.Integration.Datapads.DatapadHackingTestData;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary><b>Encrypt a datapad</b> on the Computer screen: what it shows, saves and refuses (SPEC-67).</summary>
[Collection("DatapadHacking database")]
public sealed class DatapadEncryptionApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot SkillRequired = new(HttpStatusCode.Forbidden, "errors.characterSkillRequired");
    private static readonly ErrorSnapshot NotFound = new(HttpStatusCode.NotFound, "errors.notFound");
    private static readonly ErrorSnapshot Changed = new(HttpStatusCode.Conflict, "errors.changedOnAnotherDevice");
    private static readonly ErrorSnapshot ReadOnly = new(HttpStatusCode.Conflict, "errors.datapadReadOnly");
    private static readonly ErrorSnapshot LevelNotAllowed = new(HttpStatusCode.Forbidden, "errors.encryptionLevelNotAllowed");

    private static readonly Dictionary<int, long> NoTimes = [];

    private readonly DatapadEncryptionTestData _data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData("POST", "")]
    [InlineData("GET", "/5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01")]
    [InlineData("GET", "/5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01/items/5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a02/levels")]
    [InlineData("POST", "/5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01/items/5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a02/encryption")]
    public async Task EveryRequestNeedsAccessCybersecurity(string method, string path)
    {
        var kira = await _data.Hacking.Challenges.HackerAsync();
        object? payload = method == "GET" ? null
            : path.Length == 0 ? new { accessCode = "ABC123" }
            : new { requestId = Guid.NewGuid(), level = 1, version = 1 };

        using var response = await _data.Hacking.Characters.SendAsync(kira, HttpMethod.Parse(method),
            $"{DatapadEncryptionTestData.EncryptionPath}{path}", payload);

        Assert.Equal(SkillRequired, await ErrorAsync(response));
    }

    [Theory]
    [InlineData(DatapadTarget)]
    [InlineData(FolderTarget)]
    [InlineData(FileTarget)]
    public async Task OpenItemIsEncrypted(string target)
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();

        await _data.EncryptedAsync(vex, ItemOf(datapad, target), 4);

        Assert.Equal(target switch { DatapadTarget => (4, 0, 0), FolderTarget => (0, 4, 0), _ => (0, 0, 4) },
            await LevelsOfAsync(datapad));
    }

    [Theory]
    [InlineData(DatapadTarget)]
    [InlineData(FolderTarget)]
    [InlineData(FileTarget)]
    public async Task LockedItemOffersNoLevels(string target)
    {
        var datapad = await LockedAsync(target);
        var vex = await _data.HelperAsync();

        using var response = await _data.GetLevelsAsync(vex, ItemOf(datapad, target));

        Assert.Equal(NotFound, await ErrorAsync(response));
    }

    [Theory]
    [InlineData(DatapadTarget)]
    [InlineData(FolderTarget)]
    [InlineData(FileTarget)]
    public async Task LockedItemIsNotEncrypted(string target)
    {
        var datapad = await LockedAsync(target);
        var vex = await _data.HelperAsync();

        using var response = await _data.SaveAsync(vex,
            new OfferedLevels(await _data.ItemPathAsync(vex, ItemOf(datapad, target)), 1, NoTimes), 5);

        Assert.Equal(Changed, await ErrorAsync(response));
    }

    [Fact]
    public async Task ReadOnlyDatapadLinksNoLevels()
    {
        await _data.Hacking.DatapadAsync(0);

        using var response = await _data.OpenAsync(await _data.HelperAsync());

        Assert.DoesNotContain("encryption-levels", await response.Content.ReadAsStringAsync(DatapadTestData.Token));
    }

    [Fact]
    public async Task ReadOnlyDatapadIsNotEncrypted()
    {
        var datapad = await _data.Hacking.DatapadAsync(0);
        var vex = await _data.HelperAsync();

        using var response = await _data.SaveAsync(vex,
            new OfferedLevels(await _data.ItemPathAsync(vex, datapad.DatapadId), 1, NoTimes), 5);

        Assert.Equal(ReadOnly, await ErrorAsync(response));
    }

    [Fact]
    public async Task DatapadTurnedReadOnlyDuringTheGameIsNotEncrypted()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.LevelsAsync(vex, datapad.FileId);
        await _data.Hacking.ChangeDifficultyAsync(datapad, 0);

        using var response = await _data.SaveAsync(vex, offered, 5);

        Assert.Equal(ReadOnly, await ErrorAsync(response));
    }

    [Fact]
    public async Task OnlyLevelsAboveTheHighestOnThePathAreOffered()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        await _data.EncryptedAsync(vex, datapad.DatapadId, 3);

        var offered = await _data.LevelsAsync(vex, datapad.FileId);

        Assert.Equal([4, 5], offered.Times.Keys.Order());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task LevelNotAboveTheHighestOnThePathIsRefused(int level)
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        await _data.EncryptedAsync(vex, datapad.DatapadId, 3);

        using var response = await _data.SaveAsync(vex, await _data.LevelsAsync(vex, datapad.FileId), level);

        Assert.Equal(Changed, await ErrorAsync(response));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task LevelOutsideTheCharactersOwnIsRefused(int level)
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();

        using var response = await _data.SaveAsync(vex, await _data.LevelsAsync(vex, datapad.FileId), level);

        Assert.Equal(LevelNotAllowed, await ErrorAsync(response));
    }

    [Fact]
    public async Task NoActionIsOfferedWhenNoLevelIsLeft()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        await _data.EncryptedAsync(vex, datapad.FileId, 5);

        Assert.Null((await _data.LevelsAsync(vex, datapad.FileId)).Version);
    }

    [Fact]
    public async Task LevelsCarryTheSettingsInForce()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        await _data.Hacking.Challenges.SaveSettingsAsync(HackingSettings.Default with
        {
            MaxKeystrokesPerSecond = 7,
            EncryptionSecondsPerLevel = 11
        });

        var levels = await ReadAsync(await _data.GetLevelsAsync(vex, datapad.FileId));

        Assert.Equal((7, 11), (levels.Property("maxKeystrokesPerSecond").GetInt32(),
            levels.Property("choices")[0].GetProperty("seconds").GetInt32()));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FileChangedOrRemovedDuringTheGameIsNotEncrypted(bool isRemoved)
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.LevelsAsync(vex, datapad.FileId);
        if (isRemoved)
        {
            await _data.Hacking.RemoveFileAsync(datapad);
        }
        else
        {
            await _data.Hacking.ChangeFileAsync(datapad, 0, title: "New plan");
        }

        using var response = await _data.SaveAsync(vex, offered, 5);

        Assert.Equal(Changed, await ErrorAsync(response));
    }

    [Fact]
    public async Task SecondOfTwoCharactersIsRefusedAlsoWithAHigherLevel()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var nova = await _data.HelperAsync("Nova");
        var offered = await _data.LevelsAsync(nova, datapad.FileId);
        await _data.EncryptedAsync(vex, datapad.FileId, 2);

        using var response = await _data.SaveAsync(nova, offered, 5);

        Assert.Equal(Changed, await ErrorAsync(response));
    }

    [Fact]
    public async Task OnlyOneOfTwoEncryptionsAtTheSameMomentIsSaved()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var nova = await _data.HelperAsync("Nova");
        var vexOffered = await _data.LevelsAsync(vex, datapad.FileId);
        var novaOffered = await _data.LevelsAsync(nova, datapad.FileId);

        var responses = await Task.WhenAll(
            _data.SaveAsync(vex, vexOffered, 3), _data.SaveAsync(nova, novaOffered, 5));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict],
            responses.Select(response => response.StatusCode).Order());
    }

    [Fact]
    public async Task RepeatedSavingReturnsTheFirstResultAndChangesNothingMore()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.LevelsAsync(vex, datapad.FileId);
        var requestId = Guid.NewGuid();
        (await _data.SaveAsync(vex, offered, 3, requestId)).Dispose();

        using var again = await _data.SaveAsync(vex, offered, 3, requestId);

        Assert.Equal((HttpStatusCode.OK, 1), (again.StatusCode, await EncryptionsAsync(datapad)));
    }

    [Fact]
    public async Task RequestIdOfAnotherEncryptionIsRefused()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.LevelsAsync(vex, datapad.FileId);
        var requestId = Guid.NewGuid();
        (await _data.SaveAsync(vex, offered, 3, requestId)).Dispose();

        using var other = await _data.SaveAsync(vex, offered, 4, requestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestIdInUse"), await ErrorAsync(other));
    }

    [Fact]
    public async Task NoAnswerHoldsTheTextOfAFile()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        using var opened = await _data.OpenAsync(vex);
        using var levels = await _data.GetLevelsAsync(vex, datapad.FileId);
        using var saved = await _data.SaveAsync(vex, await _data.LevelsAsync(vex, datapad.FileId), 3);

        var answers = await Task.WhenAll(new[] { opened, levels, saved }
            .Select(response => response.Content.ReadAsStringAsync(DatapadTestData.Token)));

        Assert.DoesNotContain(answers, answer => answer.Contains("Meet at dawn"));
    }

    [Fact]
    public async Task ManagementShowsTheNewLevelAndCanStillChangeIt()
    {
        var datapad = await _data.DatapadAsync();
        await _data.EncryptedAsync(await _data.HelperAsync(), datapad.FolderId, 4);

        await _data.Hacking.ChangeFolderAsync(datapad, 1);

        Assert.Equal((0, 1, 0), await LevelsOfAsync(datapad));
    }

    [Fact]
    public async Task HackingLogTellsWhoEncryptedWhatWithItsOldAndNewLevel()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        await _data.EncryptedAsync(vex, datapad.FileId, 2);
        await _data.EncryptedAsync(vex, datapad.FileId, 5);

        var entry = (await new HackingLogTestData(factory).EntriesAsync())[0];

        Assert.Equal((HackingLogEntryKind.ItemEncrypted, HackingTarget.DatapadFile, "Secret plan", "Vex", 2, 5),
            (entry.Kind, entry.Target, entry.TargetName, entry.Character!.Name, entry.OldLevel, entry.NewLevel));
    }

    private async Task<HackableDatapad> LockedAsync(string target) =>
        await _data.DatapadAsync(target == DatapadTarget ? 1 : 0, target == FolderTarget ? 1 : 0, target == FileTarget ? 1 : 0);

    private static Guid ItemOf(HackableDatapad datapad, string target) =>
        target switch
        {
            DatapadTarget => datapad.DatapadId,
            FolderTarget => datapad.FolderId,
            _ => datapad.FileId
        };

    /// <summary>The levels of the datapad, its folder and its file, as Management shows them.</summary>
    private async Task<(int Datapad, int Folder, int File)> LevelsOfAsync(HackableDatapad datapad)
    {
        var details = await _data.Hacking.DetailsAsync(datapad);
        return (details.HackingDifficulty, DatapadTestData.FolderOf(details, datapad.FolderId).EncryptionLevel,
            DatapadTestData.FileOf(details, datapad.FileId).EncryptionLevel);
    }

    private async Task<int> EncryptionsAsync(HackableDatapad datapad) =>
        (await factory.LoadStreamEventsAsync(datapad.DatapadId)).Count(stored => stored.Data is DatapadItemEncrypted);
}
