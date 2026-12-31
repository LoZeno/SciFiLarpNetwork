using System.Net;
using SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;
using SciFiLarpNetwork.Backend.Domain.Events.HackingChallengeEvents;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.BreachAlerts.BreachAlertDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.BreachAlerts;

/// <summary>What tracking a hacker finds, how hard it is, and what a failure blocks (SPEC-70).</summary>
[Collection("BreachAlerts database")]
public sealed class BreachTrackingTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly ErrorSnapshot NothingToTrack = new(HttpStatusCode.Conflict, "errors.nothingToTrack");
    private static readonly ErrorSnapshot Cooldown = new(HttpStatusCode.Conflict, "errors.challengeCooldown");

    private readonly BreachAlertTestData _data = new(factory);
    private readonly HackingPlugTestData _plugs = new(factory);

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        await _data.StartAsync();
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task EachWinFindsTheNewestThingThatIsLeft()
    {
        await OpenedFilesAsync("Memo", "Map");
        var (defender, alert) = await AlertedAsync();
        await _data.TrackAsync(defender, alert.Id);
        await _data.TrackAsync(defender, alert.Id);

        Assert.Equal(["Memo", "Map"], await _data.FoundAsync(defender));
    }

    [Fact]
    public async Task CopyOfAnEarlierBreachOfTheDayIsFound()
    {
        var file = await _data.Files.FileAsync();
        await _data.Files.OpenStorageAsync();
        await ChooseDatapadAsync();
        await CopyAsync(file);
        await _data.SpendAsync(minutes: 2, seconds: 50);
        await _data.LeaveAsync();
        await _data.ComeBackAsync();
        var (defender, alert) = await AlertedAsync();
        await _data.TrackAsync(defender, alert.Id);

        Assert.Equal(["copied"], await ActionsAsync(defender));
    }

    [Fact]
    public async Task ThingOfALaterBreachIsNotFound()
    {
        var (defender, alert) = await AlertedAsync();
        await _data.GoRemoteAsync();
        await _data.Files.FileAsync();
        await _data.Files.OpenStorageAsync();

        Assert.Equal(NothingToTrack, await _data.TrackingRefusalAsync(defender, alert.Id));
    }

    [Fact]
    public async Task ThingOfAnotherHackerIsNotFound()
    {
        var other = await _data.Breaches.HackingAsync(await _data.CharacterAsync("Vex", [GameFlag.AccessHacking]), _data.Network);
        await _data.Files.Storages.FileAsync(_data.Files.Owner);
        await _data.Files.Nodes.OpenAsync(other, await _data.Files.NodeIdAsync());
        var (defender, alert) = await AlertedAsync();

        Assert.Equal(NothingToTrack, await _data.TrackingRefusalAsync(defender, alert.Id));
    }

    [Fact]
    public async Task ThingOfAnotherNetworkIsNotFound()
    {
        var other = await _data.Breaches.NetworkAsync(level: 0, code: "other");
        var elsewhere = await _data.Breaches.HackingAsync(_data.Hacker, other);
        var target = await _data.Files.Nodes.TargetAsync(other.NetworkId, "raven", name: "Kael Two");
        await _data.Files.Nodes.OpenAsync(elsewhere, target.Inboxes.Single().InboxId);
        await _data.ComeBackAsync();
        var (defender, alert) = await AlertedAsync();

        Assert.Equal(NothingToTrack, await _data.TrackingRefusalAsync(defender, alert.Id));
    }

    [Fact]
    public async Task ThingFoundThroughOneAlertIsNotFoundThroughAnother()
    {
        await OpenedFilesAsync();
        var (defender, first) = await AlertedAsync();
        await _data.TrackAsync(defender, first.Id);
        await _data.LeaveAsync();
        await _data.ComeBackAsync();
        var second = await _data.RaisedForAsync(defender);

        Assert.Equal(NothingToTrack, await _data.TrackingRefusalAsync(defender, second.Id));
    }

    [Fact]
    public async Task FoundFileThatIsCopiedLaterIsFoundAgain()
    {
        var file = (await OpenedFilesAsync("Memo"))[0];
        var (defender, alert) = await AlertedAsync();
        await _data.TrackAsync(defender, alert.Id);
        await ChooseDatapadAsync();
        await CopyAsync(file);
        await _data.TrackAsync(defender, alert.Id);

        Assert.Equal(["opened", "copied"], await ActionsAsync(defender));
    }

    [Fact]
    public async Task FoundFileThatIsOnlyReadAgainIsNotFoundAgain()
    {
        var file = (await OpenedFilesAsync("Memo"))[0];
        var (defender, alert) = await AlertedAsync();
        await _data.TrackAsync(defender, alert.Id);
        await _data.TrackAsync(defender, alert.Id);
        await _data.Files.OpenedAsync(file);

        Assert.Equal(NothingToTrack, await _data.TrackingRefusalAsync(defender, alert.Id));
    }

    [Fact]
    public async Task ReadingACopiedFileAgainMovesItsOpeningLast()
    {
        var file = (await OpenedFilesAsync("Memo"))[0];
        await ChooseDatapadAsync();
        await CopyAsync(file);
        factory.Clock.Advance(TimeSpan.FromSeconds(5));
        await _data.Files.OpenedAsync(file);
        var (defender, alert) = await AlertedAsync();
        await _data.TrackAsync(defender, alert.Id);

        Assert.Equal(["copied", "opened"], await ActionsAsync(defender));
    }

    [Fact]
    public async Task DefendersWhoWinAtTheSameMomentFindDifferentThings()
    {
        await OpenedFilesAsync("Memo");
        var (first, second) = await TwoAlertedAsync();
        await RaceAsync(first, second);

        Assert.Equal(2, (await FoundByBothAsync(first.Defender, second.Defender)).Distinct().Count());
    }

    [Fact]
    public async Task ThreeThingsTakeTwoDefendersThreeWins()
    {
        await OpenedFilesAsync("Memo", "Map");
        var (first, second) = await TwoAlertedAsync();
        await RaceAsync(first, second);
        await _data.TrackAsync(first.Defender, first.Alert.Id);

        Assert.Equal(NothingToTrack, await _data.TrackingRefusalAsync(second.Defender, second.Alert.Id));
    }

    [Fact]
    public async Task WinAfterAColleagueFoundTheLastThingFindsNothing()
    {
        await _data.Files.FileAsync();
        await _data.Files.OpenStorageAsync();
        var (first, second) = await TwoAlertedAsync();
        var tooLate = await _data.TrackingAsync(second.Defender, second.Alert.Id);
        await _data.TrackAsync(first.Defender, first.Alert.Id);
        using var response = await _data.Challenges.WinAsync(second.Defender, tooLate);

        Assert.Equal(NothingToTrack, await ErrorAsync(response));
    }

    [Fact]
    public async Task WinThatFindsNothingStartsNoCooldown()
    {
        await _data.Files.FileAsync();
        await _data.Files.OpenStorageAsync();
        var (first, second) = await TwoAlertedAsync();
        var tooLate = await _data.TrackingAsync(second.Defender, second.Alert.Id);
        await _data.TrackAsync(first.Defender, first.Alert.Id);
        (await _data.Challenges.WinAsync(second.Defender, tooLate)).Dispose();
        await OpenedFilesAsync("Map");

        Assert.Equal("running", (await _data.TrackingAsync(second.Defender, second.Alert.Id)).Outcome);
    }

    [Fact]
    public async Task DifficultyIsTheLevelOfTheHacker() => Assert.Equal(1, await DifficultyAfterAsync(plug: null));

    [Fact]
    public async Task HalfALevelOfBoostIsRoundedUp() => Assert.Equal(2, await DifficultyAfterAsync(PlugPower.Boost(0.5m, 9)));

    [Fact]
    public async Task GuaranteePlugMakesTheHackerHarderToTrack() =>
        Assert.Equal(5, await DifficultyAfterAsync(PlugPower.Guarantee(5)));

    [Fact]
    public async Task GuaranteePlugUnderTheLevelOfTheHackerChangesNothing()
    {
        await _data.GiveSkillsAsync(_data.Hacker.Summary,
            GameFlag.AccessHacking, GameFlag.ImprovesHacking, GameFlag.ImprovesHacking);
        await _data.LeaveAsync();
        await _data.ComeBackAsync();

        Assert.Equal(3, await DifficultyAfterAsync(PlugPower.Guarantee(1)));
    }

    [Fact]
    public async Task PlugOfAnEarlierBreachOfTheDayCounts()
    {
        await UsePlugAsync(PlugPower.Guarantee(5));
        await _data.LeaveAsync();
        await _data.ComeBackAsync();

        Assert.Equal(5, await DifficultyAfterAsync(plug: null));
    }

    [Fact]
    public async Task PlugUsedAfterTheAlertCounts()
    {
        await OpenedFilesAsync();
        var (defender, alert) = await AlertedAsync();
        await UsePlugAsync(PlugPower.Guarantee(5));

        Assert.Equal(5, await DifficultyAsync(defender, alert));
    }

    [Fact]
    public async Task StrongerPlugUsedDuringTrackingLeavesItsWin()
    {
        await OpenedFilesAsync();
        var (defender, alert) = await AlertedAsync();
        var tracking = await _data.TrackingAsync(defender, alert.Id);
        await UsePlugAsync(PlugPower.Guarantee(5));
        (await _data.Challenges.WinAsync(defender, tracking)).Dispose();

        Assert.Single(await _data.FindingsAsync(defender));
    }

    [Fact]
    public async Task StrongerPlugUsedDuringTrackingCountsForTheNextOne()
    {
        await OpenedFilesAsync();
        var (defender, alert) = await AlertedAsync();
        var tracking = await _data.TrackingAsync(defender, alert.Id);
        await UsePlugAsync(PlugPower.Guarantee(5));
        (await _data.Challenges.WinAsync(defender, tracking)).Dispose();

        Assert.Equal(5, await DifficultyAsync(defender, alert));
    }

    [Fact]
    public async Task OriginIsTheDeviceOfTheHacker()
    {
        var (defender, alert) = await RemotelyAlertedAsync();
        await _data.TrackAsync(defender, alert.OriginTargetId!.Value);

        Assert.Equal((await _data.BreachAsync()).Watch!.DeviceName,
            Assert.Single(await _data.AlertsAsync(defender)).GetProperty("origin").GetString());
    }

    [Fact]
    public async Task OriginIsFoundOnlyOnce()
    {
        var (defender, alert) = await RemotelyAlertedAsync();
        await _data.TrackAsync(defender, alert.OriginTargetId!.Value);

        Assert.Equal(NothingToTrack, await _data.TrackingRefusalAsync(defender, alert.OriginTargetId!.Value));
    }

    [Fact]
    public async Task EachDefenderFindsTheOriginForThemselves()
    {
        await _data.GoRemoteAsync();
        var (first, second) = await TwoAlertedAsync();
        await _data.TrackAsync(first.Defender, first.Alert.OriginTargetId!.Value);
        await _data.TrackAsync(second.Defender, second.Alert.OriginTargetId!.Value);

        Assert.True(Assert.Single(await _data.AlertsAsync(second.Defender)).TryGetProperty("origin", out _));
    }

    [Fact]
    public async Task FailureBlocksBothChoices()
    {
        await OpenedFilesAsync();
        var (defender, alert) = await RemotelyAlertedAsync();
        await _data.FailTrackingAsync(defender, alert.Id);

        Assert.Equal((Cooldown, Cooldown),
            (await _data.TrackingRefusalAsync(defender, alert.Id),
                await _data.TrackingRefusalAsync(defender, alert.OriginTargetId!.Value)));
    }

    [Fact]
    public async Task FailureBlocksAnotherAlertOfTheSameHackersDay()
    {
        await OpenedFilesAsync();
        var (defender, first) = await AlertedAsync();
        await _data.LeaveAsync();
        await _data.ComeBackAsync();
        var second = await _data.RaisedForAsync(defender);
        await _data.FailTrackingAsync(defender, first.Id);

        Assert.Equal(Cooldown, await _data.TrackingRefusalAsync(defender, second.Id));
    }

    [Fact]
    public async Task EveryAlertOfTheSameHackersDayShowsTheWait()
    {
        await OpenedFilesAsync();
        var (defender, first) = await AlertedAsync();
        await _data.LeaveAsync();
        await _data.ComeBackAsync();
        await _data.RaiseAlertsAsync();
        await _data.FailTrackingAsync(defender, first.Id);

        Assert.All(await _data.AlertsAsync(defender),
            alert => Assert.InRange(alert.GetProperty("cooldownSeconds").GetInt32(), 1, 120));
    }

    [Fact]
    public async Task FailureDoesNotBlockAnAlertAboutAnotherHacker()
    {
        await OpenedFilesAsync();
        var other = await _data.Breaches.HackingAsync(await _data.CharacterAsync("Vex", [GameFlag.AccessHacking]), _data.Network);
        await _data.Files.Nodes.OpenAsync(other, await _data.Files.NodeIdAsync());
        var (defender, _) = await AlertedAsync();
        other = await _data.Breaches.IdentifiedAsync(other, _data.Network);
        factory.AlertDice.Number = 0;
        await _data.SpendAsync(TimeSpan.FromMinutes(3), other);
        var alerts = (await _data.StoredAsync()).Where(alert => alert.DefenderId == defender.Summary.CharacterId).ToArray();
        await _data.FailTrackingAsync(defender, alerts[0].Id);

        Assert.NotEqual(Guid.Empty, (await _data.TrackingAsync(defender, alerts[1].Id)).Id);
    }

    [Fact]
    public async Task FailureDoesNotBlockAnAlertAboutAnotherGameDay()
    {
        await OpenedFilesAsync();
        var (defender, first) = await AlertedAsync();
        _data.SignIn.SetLocalNow(NetworkSignInTestData.On(1, 12));
        await _data.ComeBackAsync();
        await _data.Files.Nodes.OpenAsync(_data.Hacker, await _data.Files.NodeIdAsync());
        defender = await _data.SignedInAsync(defender);
        var second = await _data.RaisedForAsync(defender);
        await _data.FailTrackingAsync(defender, first.Id);

        Assert.NotEqual(Guid.Empty, (await _data.TrackingAsync(defender, second.Id)).Id);
    }

    [Fact]
    public async Task FailureDoesNotBlockAnotherDefender()
    {
        await OpenedFilesAsync();
        var (first, second) = await TwoAlertedAsync();
        await _data.FailTrackingAsync(first.Defender, first.Alert.Id);
        await _data.TrackAsync(second.Defender, second.Alert.Id);

        Assert.Single(await _data.FindingsAsync(second.Defender));
    }

    [Fact]
    public async Task TrackingTakesNoPlug()
    {
        await OpenedFilesAsync();
        var (defender, alert) = await AlertedAsync();
        var plug = await _plugs.CreateAsync();

        Assert.Equal("errors.plugNotAccepted", (await _data.TrackingRefusalAsync(defender, alert.Id, plug.Code)).Code);
    }

    private async Task<(SignedInCharacter Defender, BreachAlertDocument Alert)> AlertedAsync()
    {
        var defender = await _data.SignedInDefenderAsync();
        return (defender, await _data.RaisedForAsync(defender));
    }

    private async Task<(SignedInCharacter Defender, BreachAlertDocument Alert)> RemotelyAlertedAsync()
    {
        await _data.GoRemoteAsync();
        return await AlertedAsync();
    }

    private async Task<((SignedInCharacter Defender, BreachAlertDocument Alert) First,
        (SignedInCharacter Defender, BreachAlertDocument Alert) Second)> TwoAlertedAsync()
    {
        var first = await _data.SignedInDefenderAsync();
        var second = await _data.SignedInDefenderAsync("Orin");
        await _data.RaiseAlertsAsync();
        return ((first, await _data.AlertOfAsync(first)), (second, await _data.AlertOfAsync(second)));
    }

    /// <summary>The second defender wins between what the winning key of the first read and what it saves.</summary>
    private async Task RaceAsync((SignedInCharacter Defender, BreachAlertDocument Alert) first,
        (SignedInCharacter Defender, BreachAlertDocument Alert) second)
    {
        var firstTracking = await _data.TrackingAsync(first.Defender, first.Alert.Id);
        var secondTracking = await _data.TrackingAsync(second.Defender, second.Alert.Id);
        factory.NextCommit.ArmBeforeSaveOf<HackedThingFound>(async () =>
            (await _data.Challenges.WinAsync(second.Defender, secondTracking)).Dispose());
        (await _data.Challenges.WinAsync(first.Defender, firstTracking)).Dispose();
    }

    private async Task<string[]> FoundByBothAsync(SignedInCharacter first, SignedInCharacter second) =>
        [.. await _data.FoundAsync(first), .. await _data.FoundAsync(second)];

    /// <summary>The hacker opens the Storage and then one file of each title.</summary>
    private async Task<Guid[]> OpenedFilesAsync(params string[] titles)
    {
        await _data.Files.FileAsync($"Unread {Guid.NewGuid():N}");
        await _data.Files.OpenStorageAsync();
        var files = new List<Guid>();
        foreach (var title in titles)
        {
            files.Add(await _data.Files.FileAsync(title));
            factory.Clock.Advance(TimeSpan.FromSeconds(1));
            await _data.Files.OpenedAsync(files[^1]);
        }

        return [.. files];
    }

    private async Task ChooseDatapadAsync()
    {
        await new DatapadReaderTestData(factory).ReadWriteAsync();
        await _data.Files.ChooseDatapadAsync(DatapadReaderTestData.Code);
    }

    private async Task CopyAsync(Guid fileId)
    {
        factory.Clock.Advance(TimeSpan.FromSeconds(1));
        using var response = await _data.Files.SendCopyAsync(fileId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    /// <summary>The hacker opens a locked file with a plug.</summary>
    private async Task UsePlugAsync(PlugPower power)
    {
        var plug = await _plugs.CreateAsync(HackingPlugTestData.Spike with { Power = power });
        await _data.Files.FileAsync($"Unread {Guid.NewGuid():N}");
        await _data.Files.Nodes.OpenAsync(_data.Hacker, await _data.Files.NodeIdAsync());
        var file = await _data.Files.FileAsync("Locked", level: 1);
        await _data.Challenges.StartedAsync(_data.Hacker, file, plug.Code, target: "personalFile");
    }

    private async Task<int> DifficultyAfterAsync(PlugPower? plug)
    {
        if (plug is null)
        {
            await _data.Files.FileAsync($"Unread {Guid.NewGuid():N}");
            await _data.Files.Nodes.OpenAsync(_data.Hacker, await _data.Files.NodeIdAsync());
        }
        else
        {
            await UsePlugAsync(plug);
        }

        var (defender, alert) = await AlertedAsync();
        return await DifficultyAsync(defender, alert);
    }

    private async Task<int> DifficultyAsync(SignedInCharacter defender, BreachAlertDocument alert)
    {
        await _data.TrackingAsync(defender, alert.Id);
        return (await _data.Challenges.EventsAsync(defender)).OfType<HackingChallengeStarted>().Last().Difficulty;
    }

    /// <returns>What the hacker did to the thing that the defender found last, oldest first.</returns>
    private async Task<string[]> ActionsAsync(SignedInCharacter defender) =>
    [
        .. (await _data.FindingsAsync(defender))[0].GetProperty("actions").EnumerateArray()
            .Select(done => done.GetProperty("action").GetString()!)
    ];
}
