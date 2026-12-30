using System.Net;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingChallenges;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>How a node opens, how long it stays open, and what the hacking log keeps of it (WEBFORM-16).</summary>
[Collection("Breaches database")]
public sealed class BreachNodeOpeningTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly BreachNodeTestData _data = new(factory);
    private readonly HackingLogTestData _log = new(factory);

    private NetworkSummary _network = null!;
    private SignedInCharacter _hacker = null!;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        _network = await _data.Breaches.NetworkAsync(level: 0);
        _hacker = await _data.Breaches.BreachedAsync(_network);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task InboxWithoutProtectionOpensWhileTheStorageNextToItNeedsAChallenge()
    {
        var target = await TargetAsync("raven");
        await _data.FilledStorageAsync(OwnerOf(target), level: 2);
        await _data.OpenAsync(_hacker, InboxOf(target));

        Assert.Equal(
            [new NodeSnapshot("inbox", "#raven@enemy", false, true), new NodeSnapshot("storage", "#raven@enemy", true, false)],
            await _data.NodesAsync(_hacker));
    }

    [Fact]
    public async Task WonChallengeOpensTheInbox()
    {
        var node = InboxOf(await TargetAsync("raven", level: 1));
        await _data.WinAsync(_hacker, node);

        Assert.True(await _data.IsOpenAsync(_hacker, node));
    }

    [Fact]
    public async Task WonChallengeOpensTheStorage()
    {
        var node = await _data.FilledStorageAsync(OwnerOf(await TargetAsync()), level: 1);
        await _data.WinAsync(_hacker, node, "storage");

        Assert.True(await _data.IsOpenAsync(_hacker, node));
    }

    [Fact]
    public async Task FailureMakesOnlyThatNodeWait()
    {
        var target = await TargetAsync("raven", level: 1);
        await _data.FilledStorageAsync(OwnerOf(target), level: 1);
        await _data.Breaches.Challenges.FailAsync(_hacker, InboxOf(target));

        var waits = (await _data.ListAsync(_hacker)).Entities().Select(entity => entity.GetProperty("properties"))
            .Select(node => node.TryGetProperty("cooldownSeconds", out var seconds)
                            && seconds.ValueKind == System.Text.Json.JsonValueKind.Number
                ? seconds.GetInt32()
                : 0);

        Assert.Equal([120, 0], waits);
    }

    [Fact]
    public async Task OtherNodesAreStillPlayableAfterAFailure()
    {
        var target = await TargetAsync("raven", level: 1);
        var storage = await _data.FilledStorageAsync(OwnerOf(target), level: 1);
        await _data.Breaches.Challenges.FailAsync(_hacker, InboxOf(target));
        await _data.WinAsync(_hacker, storage, "storage");

        Assert.True(await _data.IsOpenAsync(_hacker, storage));
    }

    [Fact]
    public async Task NodeIsClosedAgainInTheNextBreach()
    {
        var node = InboxOf(await TargetAsync("raven"));
        await _data.OpenAsync(_hacker, node);
        var again = await _data.Breaches.HackingAsync(_hacker, _network);

        Assert.False(await _data.IsOpenAsync(again, node));
    }

    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(1, 0, true)]
    [InlineData(1, 2, false)]
    [InlineData(0, 1, false)]
    public async Task OnlyARaisedLevelClosesAnOpenInbox(int before, int after, bool isOpen)
    {
        var target = await TargetAsync("raven", level: before);
        await OpenAsync(InboxOf(target), "inbox", before);
        await _data.SetInboxAsync(target, level: after);

        Assert.Equal(isOpen, await _data.IsOpenAsync(_hacker, InboxOf(target)));
    }

    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(1, 2, false)]
    [InlineData(0, 1, false)]
    public async Task OnlyARaisedLevelClosesAnOpenStorage(int before, int after, bool isOpen)
    {
        var owner = OwnerOf(await TargetAsync());
        var node = await _data.FilledStorageAsync(owner, before);
        await OpenAsync(node, "storage", before);
        await _data.SetStorageLevelAsync(owner, after);

        Assert.Equal(isOpen, await _data.IsOpenAsync(_hacker, node));
    }

    [Fact]
    public async Task LevelRaisedAndLoweredAgainLeavesTheNodeClosed()
    {
        var target = await TargetAsync("raven", level: 1);
        await _data.WinAsync(_hacker, InboxOf(target));
        await _data.SetInboxAsync(target, level: 3);
        await _data.SetInboxAsync(target, level: 1);

        Assert.False(await _data.IsOpenAsync(_hacker, InboxOf(target)));
    }

    [Fact]
    public async Task NodeClosedByARaisedLevelOpensAgainWithANewChallenge()
    {
        var target = await TargetAsync("raven");
        await _data.OpenAsync(_hacker, InboxOf(target));
        await _data.SetInboxAsync(target, level: 1);
        await _data.WinAsync(_hacker, InboxOf(target));

        Assert.True(await _data.IsOpenAsync(_hacker, InboxOf(target)));
    }

    [Fact]
    public async Task LevelRaisedDuringTheChallengeKeepsTheNodeClosed()
    {
        var target = await TargetAsync("raven", level: 1);
        var challenge = await _data.Breaches.Challenges.StartedAsync(_hacker, InboxOf(target));
        await _data.SetInboxAsync(target, level: 2);

        using var response = await _data.Breaches.Challenges.WinAsync(_hacker, challenge);

        Assert.Equal(("errors.challengeTargetChanged", false),
            ((await ErrorAsync(response)).Code, await _data.IsOpenAsync(_hacker, InboxOf(target))));
    }

    [Fact]
    public async Task NodeOpenedWhileTheBreachEndsIsRefused()
    {
        var node = InboxOf(await TargetAsync("raven"));
        factory.NextCommit.ArmBeforeSaveOf<BreachNodeOpened>(() => _data.Breaches.LeaveAsync(_hacker));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.breachEnded"),
            await _data.OpenRefusalAsync(_hacker, node));
    }

    [Fact]
    public async Task OpeningAnOpenNodeAgainIsRecordedOnce()
    {
        var node = InboxOf(await TargetAsync("raven"));
        await _data.OpenAsync(_hacker, node);
        await _data.OpenAsync(_hacker, node);

        Assert.Single((await _data.Breaches.EventsAsync(_hacker, _network)).OfType<BreachNodeOpened>());
    }

    [Fact]
    public async Task ChallengeOfAnOpenNodeIsNotNeeded()
    {
        var node = InboxOf(await TargetAsync("raven", level: 1));
        await _data.WinAsync(_hacker, node);
        (await _data.Breaches.Challenges.StartAsync(_hacker, node)).Dispose();

        Assert.Single((await _data.Breaches.EventsAsync(_hacker, _network)).OfType<BreachNodeOpened>());
    }

    [Fact]
    public async Task OpeningKeepsTheAddressTheHackerSaw()
    {
        var target = await TargetAsync("raven");
        var node = await _data.FilledStorageAsync(OwnerOf(target));
        await _data.OpenAsync(_hacker, node);

        Assert.Equal([(BreachNodeKind.Storage, "#raven@enemy")],
            (await _data.Breaches.EventsAsync(_hacker, _network)).OfType<BreachNodeOpened>()
            .Select(opened => (opened.Kind, opened.Label)));
    }

    [Fact]
    public async Task HackingLogTellsWhichInboxWasOpened()
    {
        await _data.WinAsync(_hacker, InboxOf(await TargetAsync("raven", level: 1)));

        var entry = await OpeningAsync();

        Assert.Equal((HackingTarget.Inbox, "#raven@enemy (Mira Sol)", "Kira", "Network enemy", 1, true, true),
            (entry.Target, entry.TargetName, entry.Character?.Name, entry.NetworkName, entry.Difficulty,
                entry.BreachId is not null, entry.ChallengeId is not null));
    }

    [Fact]
    public async Task HackingLogTellsWhichStorageWasOpenedWithoutAChallenge()
    {
        var node = await _data.FilledStorageAsync(OwnerOf(await TargetAsync("raven")));
        await _data.OpenAsync(_hacker, node);

        var entry = await OpeningAsync();

        Assert.Equal((HackingTarget.Storage, $"#{node:D}@enemy (Mira Sol)", 0, null),
            (entry.Target, entry.TargetName, entry.Difficulty, entry.ChallengeId));
    }

    [Fact]
    public async Task HackingLogHoldsNoCodesAndNoFiles()
    {
        var node = await _data.FilledStorageAsync(OwnerOf(await TargetAsync("raven")), level: 1);
        await _data.WinAsync(_hacker, node, "storage");

        await _log.AssertHoldsNoneOfAsync(_hacker.CardCode!, "Memo", "Run *now*.");
    }

    private static Guid InboxOf(CharacterSummary character) => character.Inboxes.Single().InboxId;

    private Task<CharacterSummary> TargetAsync(string? inbox = null, int level = 0) =>
        _data.TargetAsync(_network.NetworkId, inbox, level: level);

    private StorageOwner OwnerOf(CharacterSummary character) => new(character.CharacterId, _network.NetworkId);

    private Task OpenAsync(Guid node, string target, int level) =>
        level == 0 ? _data.OpenAsync(_hacker, node) : _data.WinAsync(_hacker, node, target);

    private async Task<Application.HackingLog.HackingLogEntry> OpeningAsync() =>
        Assert.Single(await _log.EntriesAsync(), entry => entry.Kind == HackingLogEntryKind.TargetOpened);
}
