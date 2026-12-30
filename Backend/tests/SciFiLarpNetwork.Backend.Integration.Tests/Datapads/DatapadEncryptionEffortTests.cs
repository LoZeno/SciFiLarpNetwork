using System.Net;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Datapads;

/// <summary>What an encryption of a datapad takes, and when the server accepts it (SPEC-73).</summary>
[Collection("DatapadHacking database")]
public sealed class DatapadEncryptionEffortTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot TooEarly = new(HttpStatusCode.Conflict, "errors.encryptionTooEarly");
    private static readonly ErrorSnapshot ContentGrew = new(HttpStatusCode.Conflict, "errors.encryptionContentGrew");

    private readonly DatapadEncryptionTestData _data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task FileTakesTheTimeOfItsLevels()
    {
        var datapad = await _data.DatapadAsync();

        Assert.Equal(120, (await _data.LevelsAsync(await _data.HelperAsync(), datapad.FileId)).Times[4]);
    }

    [Fact]
    public async Task FolderTakesHalfTheTimeOfItsFiles()
    {
        var datapad = await _data.DatapadAsync();
        await _data.AddFilesAsync(datapad, 2);

        Assert.Equal(180, (await _data.LevelsAsync(await _data.HelperAsync(), datapad.FolderId)).Times[4]);
    }

    [Fact]
    public async Task DatapadCountsAsTenItems()
    {
        var datapad = await _data.DatapadAsync();

        Assert.Equal(600, (await _data.LevelsAsync(await _data.HelperAsync(), datapad.DatapadId)).Times[4]);
    }

    [Fact]
    public async Task LockedFolderCountsAsOneItemWhateverIsInside()
    {
        await _data.Hacking.Challenges.SaveSettingsAsync(HackingSettings.Default with { EncryptionMinimumItems = 1 });
        var datapad = await _data.DatapadAsync(folderLevel: 3);
        await _data.AddFilesAsync(datapad, 4);

        Assert.Equal(60, (await _data.LevelsAsync(await _data.HelperAsync(), datapad.DatapadId)).Times[4]);
    }

    [Fact]
    public async Task SavingBeforeTheShortestTimeIsRefused()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.LevelsAsync(vex, datapad.FileId);
        factory.Clock.Advance(TimeSpan.FromSeconds(60));

        using var response = await _data.SaveNowAsync(vex, offered, 4);

        Assert.Equal(TooEarly, await ErrorAsync(response));
    }

    [Fact]
    public async Task SameSavingIsAcceptedOnceTheTimeHasPassed()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.LevelsAsync(vex, datapad.FileId);
        var requestId = Guid.NewGuid();
        using var early = await _data.SaveNowAsync(vex, offered, 4, requestId);

        using var response = await _data.SaveAsync(vex, offered, 4, requestId);

        Assert.Equal((HttpStatusCode.Conflict, HttpStatusCode.OK), (early.StatusCode, response.StatusCode));
    }

    [Fact]
    public async Task GameThatWasNeverStartedSavesNothing()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.ShownLevelsAsync(vex, datapad.FileId);

        using var response = await _data.SaveAsync(vex, offered, 4);

        Assert.Equal(TooEarly, await ErrorAsync(response));
    }

    [Fact]
    public async Task StartingAgainGoesOnWithTheSameTime()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.LevelsAsync(vex, datapad.FileId);
        factory.Clock.Advance(TimeSpan.FromSeconds(120));
        using var again = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);

        using var response = await _data.SaveNowAsync(vex, offered, 4);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GameGoesOnAfterTheDatapadIsOpenedAgain()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        await _data.LevelsAsync(vex, datapad.FileId);
        factory.Clock.Advance(TimeSpan.FromSeconds(120));
        await _data.OpenedAsync(vex);

        using var response = await _data.SaveNowAsync(vex, await _data.LevelsAsync(vex, datapad.FileId), 4);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task StartingAgainAnswersWithTheSameGame()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.ShownLevelsAsync(vex, datapad.FileId);
        using var first = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);

        using var again = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);

        Assert.Equal(await GameIdAsync(first), await GameIdAsync(again));
    }

    [Fact]
    public async Task GameStartedAnewAfterTheFolderGrewIsAnotherGame()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.ShownLevelsAsync(vex, datapad.FolderId);
        using var first = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);
        await _data.AddFilesAsync(datapad, 3);

        using var again = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);

        Assert.NotEqual(await GameIdAsync(first), await GameIdAsync(again));
    }

    [Fact]
    public async Task GameIsStartedAnewWhenOnlyALowerLevelNeedsMore()
    {
        var datapad = await _data.DatapadAsync();
        await _data.AddFilesAsync(datapad, 4);
        var vex = await _data.HelperAsync();
        foreach (var file in (await _data.Hacking.DetailsAsync(datapad)).Files.Where(file => file.FileId != datapad.FileId))
        {
            await _data.EncryptedAsync(vex, file.FileId, 2);
        }

        var offered = await _data.ShownLevelsAsync(vex, datapad.FolderId);
        using var first = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);
        await _data.Hacking.RemoveFilesAsync(datapad, level: 2);
        await _data.AddFilesAsync(datapad, 2);

        using var again = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);

        Assert.NotEqual(await GameIdAsync(first), await GameIdAsync(again));
    }

    [Fact]
    public async Task GameStartedAnewAfterTheFolderShrankTakesLessTime()
    {
        var datapad = await _data.DatapadAsync();
        await _data.AddFilesAsync(datapad, 3);
        var vex = await _data.HelperAsync();
        var offered = await _data.LevelsAsync(vex, datapad.FolderId);
        await _data.Hacking.RemoveFilesAsync(datapad, level: 0);

        using var again = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);

        Assert.Equal(120, DatapadEncryptionTestData.Choices(await ReadAsync(again))[4]);
    }

    [Theory]
    [InlineData(200, 0)]
    [InlineData(0, 200)]
    public async Task OnlyTimePlayedKeepsALongerGameAfterTheFolderShrank(int secondsSinceTheStart, int playedSeconds)
    {
        var datapad = await _data.DatapadAsync();
        await _data.AddFilesAsync(datapad, 3);
        var vex = await _data.HelperAsync();
        var offered = await _data.LevelsAsync(vex, datapad.FolderId);
        factory.Clock.Advance(TimeSpan.FromSeconds(secondsSinceTheStart));
        await _data.Hacking.RemoveFilesAsync(datapad, level: 0);

        using var again = await _data.StartAsync(vex, offered.Path, offered.Version!.Value, playedSeconds);

        Assert.Equal(120, DatapadEncryptionTestData.Choices(await ReadAsync(again))[4]);
    }

    [Fact]
    public async Task GameGoesOnAfterTheFolderShrankWhenANewOneWouldTakeLonger()
    {
        var datapad = await _data.DatapadAsync();
        await _data.AddFilesAsync(datapad, 3);
        var vex = await _data.HelperAsync();
        var offered = await _data.ShownLevelsAsync(vex, datapad.FolderId);
        using var first = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);
        factory.Clock.Advance(TimeSpan.FromSeconds(200));
        await _data.Hacking.RemoveFilesAsync(datapad, level: 0);

        using var again = await _data.StartAsync(vex, offered.Path, offered.Version!.Value, playedSeconds: 200);

        Assert.Equal(await GameIdAsync(first), await GameIdAsync(again));
    }

    [Fact]
    public async Task NegativeTimePlayedDoesNotStartAGameAnew()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.ShownLevelsAsync(vex, datapad.FolderId);
        using var first = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);

        using var again = await _data.StartAsync(vex, offered.Path, offered.Version!.Value, playedSeconds: -1);

        Assert.Equal(await GameIdAsync(first), await GameIdAsync(again));
    }

    [Fact]
    public async Task LowerSettingsDoNotStartAGameAnew()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.ShownLevelsAsync(vex, datapad.FolderId);
        using var first = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);
        await _data.Hacking.Challenges.SaveSettingsAsync(HackingSettings.Default with { EncryptionSecondsPerLevel = 1 });

        using var again = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);

        Assert.Equal(await GameIdAsync(first), await GameIdAsync(again));
    }

    [Fact]
    public async Task GameGoesOnAfterTheFolderShrankWhenHigherSettingsMakeANewOneLonger()
    {
        var datapad = await _data.DatapadAsync();
        await _data.AddFilesAsync(datapad, 3);
        var vex = await _data.HelperAsync();
        var offered = await _data.ShownLevelsAsync(vex, datapad.FolderId);
        using var first = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);
        await _data.Hacking.RemoveFilesAsync(datapad, level: 0);
        await _data.Hacking.Challenges.SaveSettingsAsync(HackingSettings.Default with { EncryptionSecondsPerLevel = 120 });

        using var again = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);

        Assert.Equal(await GameIdAsync(first), await GameIdAsync(again));
    }

    [Fact]
    public async Task ChangedSettingsNeverChangeAGameThatStarted()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.LevelsAsync(vex, datapad.FileId);
        await _data.Hacking.Challenges.SaveSettingsAsync(HackingSettings.Default with { EncryptionSecondsPerLevel = 300 });

        using var again = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);

        Assert.Equal(120, DatapadEncryptionTestData.Choices(await ReadAsync(again))[4]);
    }

    [Fact]
    public async Task FilesAddedDuringTheGameRefuseTheSaving()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.LevelsAsync(vex, datapad.FolderId);
        await _data.AddFilesAsync(datapad, 3);

        using var response = await _data.SaveAsync(vex, offered, 4);

        Assert.Equal(ContentGrew, await ErrorAsync(response));
    }

    [Fact]
    public async Task GameStartedAnewAfterTheFolderGrewTakesItsTimeAgain()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.LevelsAsync(vex, datapad.FolderId);
        factory.Clock.Advance(TimeSpan.FromMinutes(5));
        await _data.AddFilesAsync(datapad, 3);
        using var again = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);

        using var response = await _data.SaveNowAsync(vex, offered, 4);

        Assert.Equal(TooEarly, await ErrorAsync(response));
    }

    [Fact]
    public async Task StartAnswersWithTheLevelsLeftAfterTheFolderWasEncrypted()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.ShownLevelsAsync(vex, datapad.FileId);
        await _data.EncryptedAsync(vex, datapad.FolderId, 3);

        using var response = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);

        Assert.Equal([4, 5], DatapadEncryptionTestData.Choices(await ReadAsync(response)).Keys);
    }

    [Fact]
    public async Task StartWithNoLevelLeftOffersNone()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.ShownLevelsAsync(vex, datapad.FileId);
        await _data.EncryptedAsync(vex, datapad.FolderId, 5);

        using var response = await _data.StartAsync(vex, offered.Path, offered.Version!.Value);

        Assert.Empty(DatapadEncryptionTestData.Choices(await ReadAsync(response)));
    }

    [Fact]
    public async Task StartWithNoLevelLeftStoresNoGame()
    {
        var datapad = await _data.DatapadAsync();
        var vex = await _data.HelperAsync();
        var offered = await _data.ShownLevelsAsync(vex, datapad.FileId);
        await _data.EncryptedAsync(vex, datapad.FolderId, 5);

        (await _data.StartAsync(vex, offered.Path, offered.Version!.Value)).Dispose();

        await using var session = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        Assert.Equal([datapad.FolderId], (await session.Events.QueryRawEventDataOnly<DatapadEncryptionStarted>()
            .ToListAsync(TestContext.Current.CancellationToken)).Select(started => started.ItemId));
    }

    private static async Task<Guid> GameIdAsync(HttpResponseMessage started) =>
        (await ReadAsync(started)).Property("gameId").GetGuid();
}
