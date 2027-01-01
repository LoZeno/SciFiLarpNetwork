using System.Net;
using SciFiLarpNetwork.Backend.Application.HackingLog;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.HackingLog;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingLog;
using SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;
using SciFiLarpNetwork.Backend.Tests.Integration.Networks;
using SciFiLarpNetwork.Common.Siren;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Breaches;

/// <summary>Who may hack through a bridge, at what price, what is open then, and how it ends (SPEC-50).</summary>
[Collection("Breaches database")]
public sealed class RemoteHackingTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string ComputerPath = $"{DevicePath}/computer";
    private const string BackgroundImagePath = $"{BreachTestData.BreachPath}/background-image";
    private const string CharacterSessionPath = $"{DevicePath}/character-session";

    private static readonly ErrorSnapshot Closed = new(HttpStatusCode.Unauthorized, "errors.breachEnded");
    private static readonly ErrorSnapshot BridgeGone = new(HttpStatusCode.Conflict, "errors.bridgeGone");
    private static readonly ErrorSnapshot SkillRequired = new(HttpStatusCode.Forbidden, "errors.characterSkillRequired");

    private readonly BreachNodeTestData _nodes = new(factory);
    private readonly DatapadReaderTestData _datapads = new(factory);
    private RemoteHackingTestData _data = null!;
    private SignedInCharacter _hacker = null!;

    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        _data = new RemoteHackingTestData(factory, _nodes.Breaches);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData(false, GameFlag.AccessHacking)]
    [InlineData(false, GameFlag.GivesRemoteHacking)]
    [InlineData(true, GameFlag.AccessHacking, GameFlag.GivesRemoteHacking)]
    public async Task ComputerLinksToRemoteHackingOnlyWithBothFlags(bool isLinked, params GameFlag[] flags)
    {
        var character = await _data.Breaches.Challenges.SkilledAsync("Kira", flags);

        using var response = await _data.Breaches.SendAsync(character, HttpMethod.Get, ComputerPath);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(isLinked, body.Contains(RemoteHackingTestData.NetworksPath, StringComparison.Ordinal));
    }

    [Fact]
    public async Task CharacterSessionLinksToTheRemoteBreachWithoutTheSkill()
    {
        _hacker = await _data.Breaches.Challenges.SkilledAsync("Kira");

        using var response = await _data.Breaches.SendAsync(_hacker, HttpMethod.Get, CharacterSessionPath);

        Assert.Equal(BreachTestData.SessionPath, (await ReadAsync(response)).LinkHref(SirenRelations.HackingSession));
    }

    [Theory]
    [InlineData(GameFlag.AccessHacking)]
    [InlineData(GameFlag.GivesRemoteHacking)]
    public async Task ListNeedsBothFlags(GameFlag flag)
    {
        var character = await _data.Breaches.Challenges.SkilledAsync("Kira", flag);

        Assert.Equal(SkillRequired,
            await _data.Breaches.RefusalAsync(character, HttpMethod.Get, RemoteHackingTestData.NetworksPath));
    }

    [Fact]
    public async Task ChallengeOfAnotherNetworkNeedsTheRemoteFlag()
    {
        var hacker = await _data.Breaches.Challenges.HackerAsync();
        var network = await BridgedNetworkAsync();

        Assert.Equal(SkillRequired, await _data.StartRefusalAsync(hacker, network.NetworkId));
    }

    [Fact]
    public async Task ListHasTheEnabledNetworksOfABridgeByName()
    {
        _hacker = await _data.SignedInAsync();
        await BridgedNetworkAsync(code: "zeta");
        await BridgedNetworkAsync(code: "alpha");
        await _data.Breaches.DisableAsync(await BridgedNetworkAsync(code: "disabled"));
        await _data.Breaches.NetworkAsync(code: "unreachable");

        Assert.Equal(["Network alpha", "Network zeta"], await _data.NetworkNamesAsync(_hacker));
    }

    [Fact]
    public async Task ListIsEmptyWithoutABridge()
    {
        _hacker = await _data.SignedInAsync();
        await _data.Breaches.NetworkAsync();

        Assert.Empty(await _data.NetworkNamesAsync(_hacker));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ListTellsLevelsOnlyWhileHackersSeeThem(bool showsLevels)
    {
        _hacker = await _data.SignedInAsync();
        await BridgedNetworkAsync(level: 4);
        await _data.Breaches.Challenges.SaveSettingsAsync(HackingSettings.Default with { ShowLevelsToHackers = showsLevels });

        var network = Assert.Single((await _data.NetworksAsync(_hacker)).Entities()).GetProperty("properties");

        Assert.Equal(showsLevels, network.TryGetProperty("protectionLevel", out var level) && level.GetInt32() == 4);
    }

    [Fact]
    public async Task ListNamesTheNetworkThatIsOpen()
    {
        await BreachedAsync();
        await _data.RemoveBridgeAsync();

        Assert.Equal("Network enemy", (await _data.NetworksAsync(_hacker)).Property("openNetworkName").GetString());
    }

    [Fact]
    public async Task ListIdentifiesTheNetworkThatIsOpen()
    {
        var network = await BreachedAsync();

        Assert.Equal(network.NetworkId, (await _data.NetworksAsync(_hacker)).Property("openNetworkId").GetGuid());
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 3)]
    public async Task NetworkIsHarderByTheBonus(int level, int difficulty)
    {
        _hacker = await _data.SignedInAsync();
        var network = await BridgedNetworkAsync(level);

        Assert.Equal(difficulty, await _data.DifficultyAsync(_hacker, network.NetworkId, "network"));
    }

    [Fact]
    public async Task BonusRaisesTheHits()
    {
        _hacker = await _data.SignedInAsync();
        var network = await BridgedNetworkAsync(level: 1);

        var challenge = await _data.Breaches.Challenges.StartedAsync(_hacker, network.NetworkId, target: "network");

        Assert.Equal(HackingSettings.Default.RequiredHitsBase + (3 * HackingSettings.Default.RequiredHitsPerDifficulty),
            challenge.RequiredHits);
    }

    [Fact]
    public async Task BonusRaisesTheCooldown()
    {
        _hacker = await _data.SignedInAsync();
        var network = await BridgedNetworkAsync(level: 1);
        await _data.DifficultyAsync(_hacker, network.NetworkId, "network");

        var ended = Assert.Single(await _data.Breaches.Challenges.EndsAsync(_hacker));

        Assert.Equal(TimeSpan.FromSeconds(3 * HackingSettings.Default.CooldownSecondsPerDifficulty),
            ended.CooldownUntilUtc - ended.OccurredAtUtc);
    }

    [Fact]
    public async Task ChallengeKeepsTheBonusItStartedWith()
    {
        _hacker = await _data.SignedInAsync();
        var network = await BridgedNetworkAsync(level: 1);
        await _data.Breaches.Challenges.SaveSettingsAsync(HackingSettings.Default with { RemoteDifficultyBonus = 5 });
        await _data.DifficultyAsync(_hacker, network.NetworkId, "network");

        var started = await _data.LastStartAsync(_hacker);

        Assert.Equal((6, 5, 5), (started.Difficulty, started.RemoteBonus, started.Settings.RemoteDifficultyBonus));
    }

    [Fact]
    public async Task ChallengeThroughABridgeIsLoggedUnderTheHackedNetwork()
    {
        _hacker = await _data.SignedInAsync();
        var network = await BridgedNetworkAsync(level: 1);
        await _data.DifficultyAsync(_hacker, network.NetworkId, "network");

        var page = await new HackingLogTestData(factory)
            .PageAsync(new HackingLogQuery(AllEvents: true, NetworkId: network.NetworkId));

        Assert.Equal([HackingLogEntryKind.ChallengeStarted, HackingLogEntryKind.ChallengeFailed],
            page.Entries.Select(entry => entry.Kind).Order());
    }

    [Fact]
    public async Task NetworkWithoutProtectionOpensAtOnceWithoutABonus()
    {
        _hacker = await _data.SignedInAsync();
        var network = await BridgedNetworkAsync(level: 0);
        await _data.OpenAtOnceAsync(_hacker, network);

        Assert.Equal(HttpStatusCode.OK, await _data.BreachStatusAsync(_hacker));
    }

    [Fact]
    public async Task WonChallengeOpensTheNetwork()
    {
        _hacker = await _data.SignedInAsync();
        await _data.OpenAsync(_hacker, await BridgedNetworkAsync(level: 1));

        Assert.Equal(HttpStatusCode.OK, await _data.BreachStatusAsync(_hacker));
    }

    [Fact]
    public async Task PlugIsRefused()
    {
        _hacker = await _data.SignedInAsync();
        var network = await BridgedNetworkAsync();
        var plug = await new HackingPlugTestData(factory).CreateAsync();

        Assert.Equal("errors.plugNotAccepted",
            (await _data.StartRefusalAsync(_hacker, network.NetworkId, plugCode: plug.Code)).Code);
    }

    [Fact]
    public async Task NetworkWithoutABridgeIsRefused()
    {
        _hacker = await _data.SignedInAsync();
        var network = await _data.Breaches.NetworkAsync();

        Assert.Equal(BridgeGone, await _data.StartRefusalAsync(_hacker, network.NetworkId));
    }

    [Fact]
    public async Task OwnNetworkIsRefused()
    {
        _hacker = await _data.SignedInAsync();

        Assert.Equal(BridgeGone, await _data.StartRefusalAsync(_hacker, _data.Breaches.Characters.NetworkId));
    }

    [Fact]
    public async Task DisabledNetworkIsRefused()
    {
        _hacker = await _data.SignedInAsync();
        var network = await BridgedNetworkAsync();
        await _data.Breaches.DisableAsync(network);

        Assert.Equal(BridgeGone, await _data.StartRefusalAsync(_hacker, network.NetworkId));
    }

    [Fact]
    public async Task UnknownNetworkIsRefusedAsOneWithoutABridge()
    {
        _hacker = await _data.SignedInAsync();

        Assert.Equal(BridgeGone, await _data.StartRefusalAsync(_hacker, Guid.NewGuid()));
    }

    [Fact]
    public async Task RemovedBridgeRefusesTheChallenge()
    {
        _hacker = await _data.SignedInAsync();
        var network = await BridgedNetworkAsync();
        await _data.RemoveBridgeAsync();

        Assert.Equal(BridgeGone, await _data.StartRefusalAsync(_hacker, network.NetworkId));
    }

    [Fact]
    public async Task BridgeRemovedDuringTheBreachRefusesTheNextChallenge()
    {
        var network = await BreachedAsync();
        var inbox = await InboxAsync(network, level: 1);
        await _data.RemoveBridgeAsync();

        Assert.Equal(BridgeGone, await _data.StartRefusalAsync(_hacker, inbox, "inbox"));
    }

    [Fact]
    public async Task BridgeRemovedDuringTheBreachLeavesOpenThingsOpen()
    {
        var network = await BreachedAsync();
        var inbox = await InboxAsync(network, level: 0);
        await _nodes.OpenAsync(_hacker, inbox);
        await _data.RemoveBridgeAsync();

        Assert.True(await _nodes.IsOpenAsync(_hacker, inbox));
    }

    [Fact]
    public async Task KeysAfterTheBreachEndedAreRefusedAsClosed()
    {
        var network = await BreachedAsync();
        var inbox = await InboxAsync(network, level: 1);
        var challenge = await _data.Breaches.Challenges.StartedAsync(_hacker, inbox, target: "inbox");
        await _data.Breaches.DisableAsync(network);

        using var response = await _data.Breaches.Challenges.WinAsync(_hacker, challenge);

        Assert.Equal(Closed, await ErrorAsync(response));
    }

    [Fact]
    public async Task ChallengeStartedAfterTheBreachEndedIsRefusedAsClosed()
    {
        var network = await BreachedAsync();
        var inbox = await InboxAsync(network, level: 1);
        await _data.LeaveAsync(_hacker);

        Assert.Equal(Closed, await _data.StartRefusalAsync(_hacker, inbox, "inbox"));
    }

    [Fact]
    public async Task NetworkOpenedWhileTheHackerSignsOutIsNotLeftOpen()
    {
        _hacker = await _data.SignedInAsync();
        var network = await BridgedNetworkAsync(level: 0);
        await _data.Breaches.Challenges.SaveSettingsAsync(HackingSettings.Default with { RemoteDifficultyBonus = 0 });
        factory.NextCommit.ArmBeforeSaveOf<RemoteBreachOpened>(SignOutAsync);
        (await _data.Breaches.Challenges.StartAsync(_hacker, network.NetworkId, target: "network")).Dispose();

        Assert.Equal((HttpStatusCode.Unauthorized, 0),
            (await _data.Breaches.StatusAsync(_hacker, ComputerPath),
                (await _data.Breaches.EventsAsync(_hacker, network)).Length));
    }

    [Fact]
    public async Task SignOutWhileANetworkOpensEndsBoth()
    {
        _hacker = await _data.SignedInAsync();
        var network = await BridgedNetworkAsync(level: 0);
        await _data.Breaches.Challenges.SaveSettingsAsync(HackingSettings.Default with { RemoteDifficultyBonus = 0 });
        factory.NextCommit.ArmBeforeSaveOf<CharacterSessionEnded>(() => _data.OpenAsync(_hacker, network));
        await SignOutAsync();

        Assert.Equal((HttpStatusCode.Unauthorized, HackingSessionEndReason.Left),
            (await _data.Breaches.StatusAsync(_hacker, ComputerPath),
                Assert.Single(await _data.Breaches.EndReasonsAsync(_hacker, network))));
    }

    [Fact]
    public async Task HackersOwnDeviceThatWasTheOnlyBridgeLeavesTheBreachOpen()
    {
        _hacker = await _data.SignedInAsync();
        var network = await _data.Breaches.NetworkAsync(level: 0);
        await _data.ChangeDeviceAsync(RemoteHackingTestData.OwnTerminal, _data.Breaches.Characters.NetworkId, network.NetworkId);
        await _data.OpenAtOnceAsync(_hacker, network);
        await _data.ChangeDeviceAsync(RemoteHackingTestData.OwnTerminal, _data.Breaches.Characters.NetworkId);

        Assert.Equal(HttpStatusCode.OK, await _data.BreachStatusAsync(_hacker));
    }

    [Fact]
    public async Task InboxIsHarderByTheBonus()
    {
        var network = await BreachedAsync();

        Assert.Equal(4, await _data.DifficultyAsync(_hacker, await InboxAsync(network, level: 2), "inbox"));
    }

    [Fact]
    public async Task InboxWithoutProtectionOpensFreely()
    {
        var network = await BreachedAsync();
        var inbox = await InboxAsync(network, level: 0);
        await _nodes.OpenAsync(_hacker, inbox);

        Assert.True(await _nodes.IsOpenAsync(_hacker, inbox));
    }

    [Fact]
    public async Task WonInboxIsOpen()
    {
        var network = await BreachedAsync();
        var inbox = await InboxAsync(network, level: 1);
        await _nodes.WinAsync(_hacker, inbox);

        Assert.True(await _nodes.IsOpenAsync(_hacker, inbox));
    }

    [Fact]
    public async Task StorageIsHarderByTheBonus()
    {
        var network = await BreachedAsync();
        var target = await _nodes.TargetAsync(network.NetworkId);
        var storage = await _nodes.FilledStorageAsync(new StorageOwner(target.CharacterId, network.NetworkId), level: 1);

        Assert.Equal(3, await _data.DifficultyAsync(_hacker, storage, "storage"));
    }

    [Fact]
    public async Task NodesAreShownByAddressOnly()
    {
        var network = await BreachedAsync();
        await InboxAsync(network, level: 2);

        Assert.Equal([new NodeSnapshot("inbox", "#raven@enemy", true, false)], await _nodes.NodesAsync(_hacker));
    }

    [Fact]
    public async Task NodesSayNothingAboutTheCharacter()
    {
        var network = await BreachedAsync();
        var inbox = await InboxAsync(network, level: 0);
        await _nodes.OpenAsync(_hacker, inbox);

        using var response = await _data.Breaches.SendAsync(_hacker, HttpMethod.Get, $"{BreachNodeTestData.NodesPath}/{inbox:D}");
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.DoesNotContain("Mira Sol", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CopyGoesToTheChosenDatapad()
    {
        await BreachedAsync();
        var datapad = await _datapads.ReadWriteAsync();
        using var chosen = await _data.Breaches.SendAsync(_hacker, HttpMethod.Post, $"{BreachTestData.BreachPath}/datapad",
            new { accessCode = DatapadReaderTestData.Code });
        using var copied = await CopyAsync();

        var stored = await _datapads.Datapads.Datapads.GetDatapadAsync(datapad.DatapadId, DatapadTestData.Token);
        Assert.Equal(["Orders"], stored!.Files.Select(file => file.Title));
    }

    [Fact]
    public async Task CopyWithoutADatapadIsRefused()
    {
        await BreachedAsync();

        using var response = await CopyAsync();

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Gone, "errors.datapadNoLongerWorks"), await ErrorAsync(response));
    }

    [Fact]
    public async Task BreachIsClosedBeforeItIsOpened()
    {
        _hacker = await _data.SignedInAsync();
        await BridgedNetworkAsync();

        Assert.Equal(Closed, await RefusalAsync());
    }

    [Fact]
    public async Task ThingOfAThirdNetworkIsNotReached()
    {
        await BreachedAsync();
        var third = await BridgedNetworkAsync(code: "third");
        var inbox = await InboxAsync(third, level: 0);

        Assert.Equal(HttpStatusCode.NotFound, (await _nodes.OpenRefusalAsync(_hacker, inbox)).Status);
    }

    [Fact]
    public async Task ThingOfTheSignedInNetworkIsNotReached()
    {
        await BreachedAsync();
        var characters = _data.Breaches.Characters;
        var target = await characters.ChangeInboxAsync(await characters.SignedInAsync("Mira", inbox: null), "raven", isOpen: true);

        Assert.Equal(HttpStatusCode.NotFound,
            (await _nodes.OpenRefusalAsync(_hacker, target.Inboxes.Single().InboxId)).Status);
    }

    [Fact]
    public async Task OpeningAnotherNetworkLeavesTheFirst()
    {
        var first = await BreachedAsync();
        await _data.OpenAtOnceAsync(_hacker, await BridgedNetworkAsync(level: 0, code: "third"));

        Assert.Equal([HackingSessionEndReason.Left], await _data.Breaches.EndReasonsAsync(_hacker, first));
    }

    public static TheoryData<RemoteEnding, HackingSessionEndReason> Endings => new()
    {
        { RemoteEnding.Leave, HackingSessionEndReason.Left },
        { RemoteEnding.Silence, HackingSessionEndReason.Silent },
        { RemoteEnding.SignOut, HackingSessionEndReason.Left },
        { RemoteEnding.NetworkDisabled, HackingSessionEndReason.NetworkClosed },
        { RemoteEnding.DeviceLosesTheSignedInNetwork, HackingSessionEndReason.NetworkClosed },
        { RemoteEnding.CardPrintedAgain, HackingSessionEndReason.CardPrintedAgain }
    };

    [Theory]
    [MemberData(nameof(Endings))]
    public async Task BreachIsClosedAfterEachWayItEnds(RemoteEnding ending, HackingSessionEndReason reason)
    {
        var network = await BreachedAsync();
        await EndAsync(network, ending);

        Assert.Equal((HttpStatusCode.Unauthorized, reason),
            ((await RefusalAsync()).Status, Assert.Single(await _data.Breaches.EndReasonsAsync(_hacker, network))));
    }

    [Theory]
    [InlineData(RemoteEnding.Leave)]
    [InlineData(RemoteEnding.Silence)]
    [InlineData(RemoteEnding.NetworkDisabled)]
    public async Task HackerStaysSignedInAfterTheBreachEnds(RemoteEnding ending)
    {
        await EndAsync(await BreachedAsync(), ending);

        Assert.Equal(HttpStatusCode.OK, await _data.Breaches.StatusAsync(_hacker, ComputerPath));
    }

    [Fact]
    public async Task LeaveWithoutABreachSucceeds()
    {
        _hacker = await _data.SignedInAsync();

        await _data.LeaveAsync(_hacker);

        Assert.Equal(HttpStatusCode.OK, await _data.Breaches.StatusAsync(_hacker, ComputerPath));
    }

    [Fact]
    public async Task LeaveNeedsNoSkill()
    {
        var character = await _data.Breaches.Challenges.SkilledAsync("Kira");

        using var response = await _data.Breaches.SendAsync(character, HttpMethod.Delete, RemoteHackingTestData.RemoteBreachPath);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task BreachEndsWithTheGameDay()
    {
        var network = await BreachedAsync();
        _data.Breaches.Characters.EndGameDay();
        await _data.Breaches.SweepAsync();

        Assert.Single(await _data.Breaches.EndReasonsAsync(_hacker, network));
    }

    [Fact]
    public async Task OtherPagesDoNotKeepTheBreachAlive()
    {
        await BreachedAsync();
        for (var minute = 0; minute < 3; minute++)
        {
            factory.Clock.Advance(TimeSpan.FromMinutes(1));
            await _data.NetworksAsync(_hacker);
        }

        Assert.Equal(Closed, await RefusalAsync());
    }

    [Fact]
    public async Task StaleCookieOfTheHackingAccessDoesNotHideTheRemoteBreach()
    {
        await BreachedAsync();
        _hacker = _hacker with { Cookies = $"{_hacker.Cookies}; hacking-session=stale" };

        Assert.Equal(HttpStatusCode.OK, await _data.BreachStatusAsync(_hacker));
    }

    [Fact]
    public async Task RemoteBreachIsLeftWithoutSigningOut()
    {
        await BreachedAsync();

        Assert.Equal(RemoteHackingTestData.RemoteBreachPath, (await SessionAsync()).ActionHref("leave"));
    }

    [Fact]
    public async Task SessionTellsThatTheBreachIsRemote()
    {
        await BreachedAsync();

        Assert.True((await SessionAsync()).Property("isRemote").GetBoolean());
    }

    [Fact]
    public async Task RemoteBreachDoesNotLinkToANetworkThatTheDeviceMayNotOpen()
    {
        await BreachedAsync();

        Assert.Null((await SessionAsync()).LinkHref(SirenRelations.Network));
    }

    [Fact]
    public async Task RemoteBreachBringsTheLookOfItsNetwork()
    {
        await BreachedAsync();

        var network = Assert.Single((await SessionAsync()).Entities()).GetProperty("properties");

        Assert.Equal(("Network enemy", "red"), (network.GetProperty("name").GetString(), network.GetProperty("theme").GetString()));
    }

    [Fact]
    public async Task RemoteBreachServesTheBackgroundImageItLinks()
    {
        var content = NetworkTestImages.Png(size: 1024);
        await _data.UploadBackgroundImageAsync(await BreachedAsync(), content);

        using var response = await _data.Breaches.SendAsync(_hacker, HttpMethod.Get, (await BackgroundImageHrefAsync())!);

        Assert.Equal(content, await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task EachNetworkHasABackgroundImageAddressOfItsOwn()
    {
        await _data.UploadBackgroundImageAsync(await BreachedAsync(), NetworkTestImages.Png(size: 1024));
        var first = await BackgroundImageHrefAsync();
        var other = await BridgedNetworkAsync(level: 0, code: "third");
        await _data.UploadBackgroundImageAsync(other, NetworkTestImages.Png(size: 2048));
        await _data.OpenAtOnceAsync(_hacker, other);

        Assert.NotEqual(first, await BackgroundImageHrefAsync());
    }

    [Fact]
    public async Task BackgroundImageIsThatOfTheNetworkOpenedLast()
    {
        await _data.UploadBackgroundImageAsync(await BreachedAsync(), NetworkTestImages.Png(size: 1024));
        var other = await BridgedNetworkAsync(level: 0, code: "third");
        var content = NetworkTestImages.Png(size: 2048);
        await _data.UploadBackgroundImageAsync(other, content);
        await _data.OpenAtOnceAsync(_hacker, other);

        using var response = await _data.Breaches.SendAsync(_hacker, HttpMethod.Get, BackgroundImagePath);

        Assert.Equal(content, await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task NetworkWithoutABackgroundImageHasNoLinkToOne()
    {
        await BreachedAsync();

        Assert.Null(await BackgroundImageHrefAsync());
    }

    [Fact]
    public async Task NetworkWithoutABackgroundImageServesNone()
    {
        await BreachedAsync();

        Assert.Equal(HttpStatusCode.NotFound, await _data.Breaches.StatusAsync(_hacker, BackgroundImagePath));
    }

    [Fact]
    public async Task BackgroundImageIsClosedBeforeTheBreach()
    {
        _hacker = await _data.SignedInAsync();
        await _data.UploadBackgroundImageAsync(await BridgedNetworkAsync(), NetworkTestImages.Png(size: 1024));

        Assert.Equal(Closed, await _data.Breaches.RefusalAsync(_hacker, HttpMethod.Get, BackgroundImagePath));
    }

    [Fact]
    public async Task BackgroundImageIsClosedAfterLeave()
    {
        await _data.UploadBackgroundImageAsync(await BreachedAsync(), NetworkTestImages.Png(size: 1024));
        await _data.LeaveAsync(_hacker);

        Assert.Equal(Closed, await _data.Breaches.RefusalAsync(_hacker, HttpMethod.Get, BackgroundImagePath));
    }

    [Fact]
    public async Task BreachStartedThroughABridgeIsMarkedRemote()
    {
        var network = await BreachedAsync();

        var started = (await _data.Breaches.EventsAsync(_hacker, network))
            .OfType<Domain.Events.BreachEvents.BreachStarted>().Single();

        Assert.Equal((true, RemoteHackingTestData.OwnTerminal), (started.Watch!.IsRemote, started.Watch.DeviceName));
    }

    /// <returns>The address of the picture in the look that the session brings; <see langword="null"/> for none.</returns>
    private async Task<string?> BackgroundImageHrefAsync() =>
        new SirenDocument(Assert.Single((await SessionAsync()).Entities())) is var network
        && network.Root.TryGetProperty("links", out _)
            ? network.LinkHref(SirenRelations.BackgroundImage)
            : null;

    /// <summary>A network without protection, open through a bridge to a hacker whose own device never had it.</summary>
    private async Task<NetworkSummary> BreachedAsync()
    {
        _hacker = await _data.SignedInAsync();
        var network = await BridgedNetworkAsync(level: 0);
        await _data.OpenAtOnceAsync(_hacker, network);
        return network;
    }

    private async Task<NetworkSummary> BridgedNetworkAsync(int level = 1, string code = "enemy")
    {
        var network = await _data.Breaches.NetworkAsync(level, code);
        await _data.BridgeAsync(network, code == "enemy" ? "Bridge" : $"Bridge to {code}");
        return network;
    }

    private async Task<Guid> InboxAsync(NetworkSummary network, int level) =>
        (await _nodes.TargetAsync(network.NetworkId, "raven", level: level)).Inboxes.Single().InboxId;

    private Task<HttpResponseMessage> CopyAsync() =>
        _data.Breaches.SendAsync(_hacker, HttpMethod.Post, $"{BreachTestData.BreachPath}/copies",
            new { requestId = Guid.NewGuid(), source = "newsStory", sourceId = factory.StolenSources.Add() });

    private Task<ErrorSnapshot> RefusalAsync() =>
        _data.Breaches.RefusalAsync(_hacker, HttpMethod.Get, BreachTestData.BreachPath);

    private async Task<SirenDocument> SessionAsync()
    {
        using var response = await _data.Breaches.SendAsync(_hacker, HttpMethod.Get, BreachTestData.SessionPath);
        return await ReadAsync(response);
    }

    private async Task SignOutAsync() =>
        (await _data.Breaches.SendAsync(_hacker, HttpMethod.Delete, CharacterSessionPath)).Dispose();

    private async Task EndAsync(NetworkSummary network, RemoteEnding ending)
    {
        switch (ending)
        {
            case RemoteEnding.Leave:
                await _data.LeaveAsync(_hacker);
                break;
            case RemoteEnding.Silence:
                factory.Clock.Advance(BreachRules.MaximumSilence);
                break;
            case RemoteEnding.SignOut:
                await SignOutAsync();
                break;
            case RemoteEnding.NetworkDisabled:
                await _data.Breaches.DisableAsync(network);
                break;
            case RemoteEnding.DeviceLosesTheSignedInNetwork:
                await _data.ChangeDeviceAsync(RemoteHackingTestData.OwnTerminal, network.NetworkId);
                break;
            case RemoteEnding.CardPrintedAgain:
                await _data.Breaches.Characters.PrintCardAgainAsync(_hacker);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(ending), ending, null);
        }
    }
}

public enum RemoteEnding
{
    Leave,
    Silence,
    SignOut,
    NetworkDisabled,
    DeviceLosesTheSignedInNetwork,
    CardPrintedAgain
}
