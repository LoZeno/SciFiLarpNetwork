using System.Security.Claims;
using JasperFx.Events;
using Marten;
using Marten.Events;
using Marten.Events.Daemon.Coordination;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SciFiLarpNetwork.Backend.Api.PlayerLive;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Messages;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Application.News;
using SciFiLarpNetwork.Backend.Application.Storages.CharacterStorages;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.BreachAlerts;
using SciFiLarpNetwork.Backend.Domain.Events.BreachAlertEvents;
using SciFiLarpNetwork.Backend.Domain.Events.NewsEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.Networks;
using SciFiLarpNetwork.Backend.Domain.News;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Players;
using SciFiLarpNetwork.Common.Siren;
using static SciFiLarpNetwork.Backend.Tests.Integration.Mailbox.MailboxTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Mailbox;

/// <summary>
/// The player live updates (WEBFORM-33), with the real SignalR client over long polling, as the test server has no
/// sockets. Each signal is bare, so a handler with no parameters proves it carries nothing.
/// </summary>
[Collection("Mailbox database")]
public sealed class MailboxLiveUpdatesTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string LivePath = "/local/api/v1/device/live";
    private const string NotificationShard = "PlayerNotifications:All";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private readonly MailboxTestData data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private PlayerConnections Connections => factory.Services.GetRequiredService<PlayerConnections>();

    /// <remarks>The reset restarts the subscription; waiting for it keeps a change made in between from being skipped.</remarks>
    public async ValueTask InitializeAsync()
    {
        await factory.ResetAsync();
        await factory.Services.GetRequiredService<IProjectionCoordinator>().DaemonForMainDatabase()
            .WaitForShardToBeRunning(NotificationShard, Patience);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task MailboxLinksToTheLiveUpdates()
    {
        var kira = await data.Characters.SignedInAsync();

        Assert.Equal(LivePath, (await data.DocumentAsync(kira, MailboxPath)).LinkHref(SirenRelations.LiveUpdates));
    }

    [Fact]
    public async Task CharacterSessionLinksToTheLiveUpdates()
    {
        var kira = await data.Characters.SignedInAsync();

        Assert.Equal(LivePath, (await data.DocumentAsync(kira, "/local/api/v1/device/character-session"))
            .LinkHref(SirenRelations.LiveUpdates));
    }

    [Fact]
    public async Task RecipientAndSenderHearTheInboxChanged()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        await using var kiraLive = await ListenAsync(kira);
        await using var vexLive = await ListenAsync(vex);

        await data.SentAsync(kira, addresses: "#vex@public");

        await Task.WhenAll(kiraLive.InboxChanged.WaitAsync(Patience, Token), vexLive.InboxChanged.WaitAsync(Patience, Token));
    }

    [Fact]
    public async Task OwnerHearsThatAGameMasterSetTheLevelOfTheStorage()
    {
        var kira = await data.Characters.SignedInAsync();
        await using var live = await ListenAsync(kira);

        await factory.Services.GetRequiredService<ICharacterStorageLevelService>().SetLevelAsync(
            kira.Summary.CharacterId, data.Characters.NetworkId, new StorageLevelChange(1, 3), Token);

        await live.StorageChanged.WaitAsync(Patience, Token);
    }

    [Theory]
    [InlineData(nameof(BreachAlertRaised))]
    [InlineData(nameof(BreachAlertSeen))]
    [InlineData(nameof(HackedThingFound))]
    [InlineData(nameof(HackOriginFound))]
    public async Task DefenderHearsThatTheirBreachAlertsChanged(string change)
    {
        var kira = await data.Characters.SignedInAsync();
        await using var live = await ListenAsync(kira);

        await using var session = factory.Services.GetRequiredService<IDocumentStore>().LightweightSession();
        session.Events.Append(Guid.NewGuid(), AlertChange(change, kira.Summary.CharacterId, data.Characters.NetworkId));
        await session.SaveChangesAsync(Token);

        await live.AlertsChanged.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task OwnerHearsThatAGameMasterSetTheLevelOfTheInbox()
    {
        var kira = await data.Characters.SignedInAsync();
        var characters = factory.Services.GetRequiredService<ICharacterService>();
        var shown = (await characters.GetCharacterAsync(kira.Summary.CharacterId, Token))!;
        await using var live = await ListenAsync(kira);

        await characters.UpdateCharacterAsync(shown.CharacterId, shown.Version, CharacterDefinitions.From(shown) with
        {
            Inboxes = [new InboxInput(data.Characters.NetworkId, true, "kira", 3)]
        }, Token);

        await live.InboxChanged.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task CharacterNotReachedHearsNothing()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        var jon = await data.Characters.SignedInAsync("Jon", "jon");
        await using var vexLive = await ListenAsync(vex);
        await using var jonLive = await ListenAsync(jon);
        await data.SentAsync(kira, addresses: ["#vex@public", "#nobody@public"]);
        await vexLive.InboxChanged.WaitAsync(Patience, Token);

        await data.SentAsync(kira, addresses: "#jon@public");

        await jonLive.InboxChanged.WaitAsync(Patience, Token);
        Assert.Equal(1, jonLive.InboxSignals);
    }

    [Fact]
    public async Task ClosingTheInboxSendsTheSignal()
    {
        var kira = await data.Characters.SignedInAsync();
        await using var live = await ListenAsync(kira);

        await data.Characters.ChangeInboxAsync(kira, "kira", isOpen: false);

        await live.InboxChanged.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task ConnectionWithoutASessionIsRefused()
    {
        await using var connection = Connect("device=unknown");
        var closed = Closed(connection);

        try
        {
            await connection.StartAsync(Token);
            await closed.WaitAsync(Patience, Token);
        }
        catch (Exception failure) when (failure is HttpRequestException or InvalidOperationException)
        {
            // Refused before the connection opened.
        }

        Assert.Equal(HubConnectionState.Disconnected, connection.State);
    }

    /// <remarks>
    /// Moving the clock a day on also trips the transport's own timeouts, so the test checks the session rule on the open
    /// connection itself, then that a signal closes it.
    /// </remarks>
    [Fact]
    public async Task ConnectionEndsWithTheGameDay()
    {
        var kira = await data.Characters.SignedInAsync();
        await using var live = await ListenAsync(kira);
        var open = Assert.Single(Connections.Current);
        var check = factory.Services.GetRequiredService<PlayerSessionCheck>();
        var before = await check.IsCurrentAsync(open, Token);

        data.Characters.EndGameDay();
        var after = await check.IsCurrentAsync(open, Token);
        await data.Characters.ChangeInboxAsync(kira, "kira", isOpen: false);

        await live.Closed.WaitAsync(Patience, Token);
        Assert.Equal((true, false, 0), (before, after, live.InboxSignals));
    }

    [Fact]
    public async Task ConnectionClosesWhenTheCardIsPrintedAgainWithoutAnySignal()
    {
        var kira = await data.Characters.SignedInAsync();
        await using var live = await ListenAsync(kira);

        await data.Characters.PrintCardAgainAsync(kira);
        await factory.Services.GetRequiredService<PlayerConnectionSweep>().SweepAsync(Token);

        await live.Closed.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task ConnectionWithACurrentSessionStaysOpenAfterTheCheck()
    {
        var kira = await data.Characters.SignedInAsync();
        await using var live = await ListenAsync(kira);

        await factory.Services.GetRequiredService<PlayerConnectionSweep>().SweepAsync(Token);
        await data.Characters.ChangeInboxAsync(kira, "kira", isOpen: false);

        await live.InboxChanged.WaitAsync(Patience, Token);
        Assert.False(live.Closed.IsCompleted);
    }

    [Fact]
    public async Task NewConnectionHearsTheInboxChangedOnceItIsRegistered()
    {
        var kira = await data.Characters.SignedInAsync();
        await SettledAsync();
        await using var connection = Connect(kira.Cookies);
        var registeredAtSignal = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On(PlayerHub.InboxChangedMethod,
            () => registeredAtSignal.TrySetResult(Connections.Current.Count == 1));

        await connection.StartAsync(Token);

        Assert.True(await registeredAtSignal.Task.WaitAsync(Patience, Token));
    }

    [Fact]
    public async Task WritingAStoryTellsThePlayersOfItsNetwork()
    {
        var kira = await data.Characters.SignedInAsync();
        await using var live = await ListenAsync(kira);

        await StoryAsync(kira, await NetworkIdAsync(kira));

        await live.FeedChanged.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task EditingAStoryTellsThePlayersOfItsNetwork()
    {
        var kira = await data.Characters.SignedInAsync();
        var networkId = await NetworkIdAsync(kira);
        var story = await StoryAsync(kira, networkId);
        await using var live = await ListenAsync(kira);

        Assert.True((await Stories.EditStoryAsync(story.StoryId, story.Version,
            StoryContent(kira, networkId, "The fleet is late."), Token)).Value is not null);

        await live.FeedChanged.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task MovingAStoryToAnotherNetworkTellsThePlayersOfTheNetworkItLeft()
    {
        var kira = await data.Characters.SignedInAsync();
        var story = await StoryAsync(kira, await NetworkIdAsync(kira));
        var other = await OtherNetworkIdAsync();
        await using var live = await ListenAsync(kira);

        Assert.True((await Stories.EditStoryAsync(story.StoryId, story.Version, StoryContent(kira, other), Token))
            .Value is not null);

        await live.FeedChanged.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task HackersChangeOfAStoryTellsThePlayersOfItsNetwork()
    {
        var kira = await data.Characters.SignedInAsync();
        var story = await StoryAsync(kira, await NetworkIdAsync(kira));
        await using var live = await ListenAsync(kira);

        await HackStoryAsync(story);

        await live.FeedChanged.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task PuttingAStoryBackTellsThePlayersOfItsNetwork()
    {
        var kira = await data.Characters.SignedInAsync();
        var story = await StoryAsync(kira, await NetworkIdAsync(kira));
        await HackStoryAsync(story);
        await using var live = await ListenAsync(kira);

        Assert.NotNull((await Stories.RestoreStoryAsync(story.StoryId, story.Version + 1, Token)).Value);

        await live.FeedChanged.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task PlantingAStoryTellsThePlayersOfItsNetwork()
    {
        var kira = await data.Characters.SignedInAsync();
        var networkId = await NetworkIdAsync(kira);
        await using var live = await ListenAsync(kira);

        await PlantStoryAsync(networkId);

        await live.FeedChanged.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task EndingAPlantedStoryTellsThePlayersOfItsNetwork()
    {
        var kira = await data.Characters.SignedInAsync();
        var storyId = await PlantStoryAsync(await NetworkIdAsync(kira));
        await using var live = await ListenAsync(kira);

        Assert.NotNull((await Stories.EndPlantedStoryAsync(storyId, 1, Token)).Value);

        await live.FeedChanged.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task FlaggingAStoryTellsThePlayersOfItsNetwork()
    {
        var kira = await data.Characters.SignedInAsync();
        var networkId = await NetworkIdAsync(kira);
        var storyId = await PlantStoryAsync(networkId);
        await using var live = await ListenAsync(kira);

        await FlagStoryAsync(storyId, networkId);

        await live.FeedChanged.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task RemovingAFlagTellsThePlayersOfItsNetwork()
    {
        var kira = await data.Characters.SignedInAsync();
        var networkId = await NetworkIdAsync(kira);
        var storyId = await PlantStoryAsync(networkId);
        await FlagStoryAsync(storyId, networkId);
        await using var live = await ListenAsync(kira);

        Assert.NotNull((await Stories.RemoveFakeFlagAsync(storyId, 2, Token)).Value);

        await live.FeedChanged.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task ReadingAStoryTellsTheCharactersOtherDevices()
    {
        var kira = await data.Characters.SignedInAsync();
        var story = await StoryAsync(kira, await NetworkIdAsync(kira));
        await using var live = await ListenAsync(kira);

        await ReadStoryAsync(kira, story);

        await live.FeedChanged.WaitAsync(Patience, Token);
    }

    /// <remarks>
    /// One transaction puts the edit and the read on one page. As in <see cref="StoryOfAnotherNetworkTellsNothing"/>,
    /// the inbox signal comes after any for them.
    /// </remarks>
    [Fact]
    public async Task EditAndReadOnOnePageSendOneSignal()
    {
        var kira = await data.Characters.SignedInAsync();
        var story = await StoryAsync(kira, await NetworkIdAsync(kira));
        await using var live = await ListenAsync(kira);

        await EditAndReadTogetherAsync(kira, story);
        await SettledAsync();
        await data.Characters.ChangeInboxAsync(kira, "kira", isOpen: false);

        await live.InboxChanged.WaitAsync(Patience, Token);
        Assert.Equal(1, live.FeedSignals);
    }

    /// <remarks>As in <see cref="StoryOfAnotherNetworkTellsNothing"/>, the inbox signal comes after any for the read.</remarks>
    [Fact]
    public async Task ReadingAStoryTellsNoOtherCharacter()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        var story = await StoryAsync(kira, await NetworkIdAsync(kira));
        await using var vexLive = await ListenAsync(vex);

        await ReadStoryAsync(kira, story);
        await SettledAsync();
        await data.Characters.ChangeInboxAsync(vex, "vex", isOpen: false);

        await vexLive.InboxChanged.WaitAsync(Patience, Token);
        Assert.Equal(0, vexLive.FeedSignals);
    }

    [Fact]
    public async Task NewConnectionHearsTheFeedChangedOnceItIsRegistered()
    {
        var kira = await data.Characters.SignedInAsync();
        await SettledAsync();
        await using var connection = Connect(kira.Cookies);
        var registeredAtSignal = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.On(PlayerHub.FeedChangedMethod,
            () => registeredAtSignal.TrySetResult(Connections.Current.Count == 1));

        await connection.StartAsync(Token);

        Assert.True(await registeredAtSignal.Task.WaitAsync(Patience, Token));
    }

    /// <remarks>
    /// The story's events are settled before the inbox changes, so the inbox signal goes out on a later page, after any
    /// signal for the story; once it is heard, such a signal would have been too.
    /// </remarks>
    [Fact]
    public async Task StoryOfAnotherNetworkTellsNothing()
    {
        var kira = await data.Characters.SignedInAsync();
        var other = await OtherNetworkIdAsync();
        await using var live = await ListenAsync(kira);

        await StoryAsync(kira, other);
        await SettledAsync();
        await data.Characters.ChangeInboxAsync(kira, "kira", isOpen: false);

        await live.InboxChanged.WaitAsync(Patience, Token);
        Assert.Equal(0, live.FeedSignals);
    }

    [Fact]
    public async Task FailedCheckOfOneConnectionDoesNotStopTheSignalForTheOthers()
    {
        var kira = await data.Characters.SignedInAsync();
        await using var live = await ListenAsync(kira);
        var open = Assert.Single(Connections.Current);
        var connections = WithFailingConnection(open);
        var notifications = new SignalRPlayerNotifications(
            factory.Services.GetRequiredService<IHubContext<PlayerHub>>(), connections, FailingCheckServices(),
            NullLogger<SignalRPlayerNotifications>.Instance);

        await notifications.InboxChangedAsync([new MessageOwner(open.CharacterId, open.NetworkId)], Token);

        await live.InboxChanged.WaitAsync(Patience, Token);
    }

    [Fact]
    public async Task FailedCheckOfOneConnectionDoesNotStopTheSweepOfTheOthers()
    {
        var kira = await data.Characters.SignedInAsync();
        await using var live = await ListenAsync(kira);
        var connections = WithFailingConnection(Assert.Single(Connections.Current));
        var sweep = new PlayerConnectionSweep(connections, FailingCheck(), TimeProvider.System,
            NullLogger<PlayerConnectionSweep>.Instance);
        await data.Characters.PrintCardAgainAsync(kira);

        await sweep.SweepAsync(Token);

        await live.Closed.WaitAsync(Patience, Token);
    }

    private const string FailingSessionToken = "failing";

    /// <summary>The open connection, and another of the same character whose session check throws.</summary>
    private static PlayerConnections WithFailingConnection(PlayerConnection open)
    {
        var connections = new PlayerConnections();
        connections.Add(open with { Context = new StubCallerContext(), SessionToken = FailingSessionToken });
        connections.Add(open);
        return connections;
    }

    private static object AlertChange(string change, Guid defenderId, Guid networkId)
    {
        var id = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        return change switch
        {
            nameof(BreachAlertRaised) => new BreachAlertRaised(id, defenderId, id, id, "Vex", networkId, id, new DateOnly(2026, 7, 4),
                id, "Bridge console", IsRemote: false, now),
            nameof(BreachAlertSeen) => new BreachAlertSeen(id, defenderId, networkId, now),
            nameof(HackedThingFound) => new HackedThingFound(id, defenderId, networkId, id, id,
                new HackedThingFinding(new HackedThing(HackingTarget.Inbox, id, null, "#raven@enemy", "Mira Sol"), []), now),
            _ => new HackOriginFound(id, defenderId, networkId, id, id, "Vex", id, "Bridge console", now)
        };
    }

    private PlayerSessionCheck FailingCheck() =>
        new(factory.Services.GetRequiredService<IDeviceAccessService>(),
            new FailingSessions(factory.Services.GetRequiredService<ICharacterSessionService>()));

    private ServiceProvider FailingCheckServices() =>
        new ServiceCollection().AddSingleton(FailingCheck()).BuildServiceProvider();

    /// <summary>The real sessions, except that looking up <see cref="FailingSessionToken"/> fails as a lost database would.</summary>
    private sealed class FailingSessions(ICharacterSessionService sessions) : ICharacterSessionService
    {
        public Task<CharacterSession?> FindAsync(string? token, Guid deviceId, CancellationToken cancellationToken = default) =>
            token == FailingSessionToken
                ? throw new InvalidOperationException("The database is out of reach.")
                : sessions.FindAsync(token, deviceId, cancellationToken);

        public Task EndDeviceSessionsAsync(Guid deviceId, CharacterSessionEndReason reason,
            CancellationToken cancellationToken = default) =>
            sessions.EndDeviceSessionsAsync(deviceId, reason, cancellationToken);
    }

    private sealed class StubCallerContext : HubCallerContext
    {
        public override string ConnectionId { get; } = Guid.NewGuid().ToString();
        public override string? UserIdentifier => null;
        public override ClaimsPrincipal? User => null;
        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();
        public override IFeatureCollection Features { get; } = new FeatureCollection();
        public override CancellationToken ConnectionAborted => CancellationToken.None;

        public override void Abort()
        {
            // Nothing is open behind it.
        }
    }

    private INewsStoryService Stories => factory.Services.GetRequiredService<INewsStoryService>();

    private async Task<Guid> NetworkIdAsync(SignedInCharacter character) =>
        (await factory.Services.GetRequiredService<ICharacterService>()
            .GetCharacterAsync(character.Summary.CharacterId, Token))!.Inboxes.Single().NetworkId;

    private async Task<Guid> OtherNetworkIdAsync() =>
        (await factory.Services.GetRequiredService<INetworkService>().CreateNetworkAsync("other",
            new NetworkDefinition("Other network", null, NetworkTheme.Blue), Token)).Value!.NetworkId;

    private async Task ReadStoryAsync(SignedInCharacter reader, NewsStoryDetails story) =>
        Assert.NotNull(await factory.Services.GetRequiredService<INewsFeedService>().MarkReadAsync(
            new NewsReader(reader.Summary.CharacterId, story.Network.NetworkId), story.StoryId, story.Version, Token));

    /// <summary>Stores a change as a breach saves it.</summary>
    private async Task HackStoryAsync(NewsStoryDetails story)
    {
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().LightweightSession();
        session.Events.Append(story.StoryId, new NewsStoryHacked(story.StoryId, story.Network.NetworkId, Guid.NewGuid(),
            "Fleet destroyed", "Nobody is coming.", [], factory.Clock.GetUtcNow()));
        await session.SaveChangesAsync(Token);
    }

    /// <summary>Stores a story as a breach plants it.</summary>
    private async Task<Guid> PlantStoryAsync(Guid networkId)
    {
        var storyId = Guid.NewGuid();
        var now = factory.Clock.GetUtcNow();
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().LightweightSession();
        session.Events.StartStream(storyId, new NewsStoryPlanted(storyId, networkId, Guid.NewGuid(), "Admiral Holt",
            "Reactor leaks", "Leave the station.", now, now.AddHours(4), 2, 2, 3, Guid.NewGuid(), now));
        await session.SaveChangesAsync(Token);
        return storyId;
    }

    /// <summary>Stores a flag as a check saves it.</summary>
    private async Task FlagStoryAsync(Guid storyId, Guid networkId)
    {
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().LightweightSession();
        session.Events.Append(storyId, new NewsStoryFlagged(storyId, networkId, Guid.NewGuid(), factory.Clock.GetUtcNow()));
        await session.SaveChangesAsync(Token);
    }

    private async Task EditAndReadTogetherAsync(SignedInCharacter reader, NewsStoryDetails story)
    {
        var characterId = reader.Summary.CharacterId;
        var markId = NewsFeedRules.ReadMarkId(characterId, story.StoryId);
        var now = factory.Clock.GetUtcNow();
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().LightweightSession();
        session.Events.Append(story.StoryId, new NewsStoryEdited(story.StoryId, story.Network.NetworkId, characterId,
            "Fleet arrives", "The fleet is late.", now.AddHours(-1), now.AddHours(1), 2, [], now));
        session.Events.Append(markId, new NewsStoryRead(markId, characterId, story.StoryId, story.Version, now));
        await session.SaveChangesAsync(Token);
    }

    private NewsStoryContent StoryContent(SignedInCharacter author, Guid networkId, string body = "The fleet arrives.")
    {
        var now = factory.Clock.GetUtcNow();
        return new NewsStoryContent(networkId, author.Summary.CharacterId, "Fleet arrives", body, now.AddHours(-1),
            now.AddHours(1), 2);
    }

    private async Task<NewsStoryDetails> StoryAsync(SignedInCharacter author, Guid networkId) =>
        (await Stories.CreateStoryAsync(Guid.NewGuid(), StoryContent(author, networkId), Token)).Value!;

    /// <summary>Opens a connection and waits for the signal the hub sends once it is registered.</summary>
    private async Task<LiveListener> ListenAsync(SignedInCharacter character)
    {
        await SettledAsync();
        var connection = Connect(character.Cookies);
        var listener = new LiveListener(connection, Closed(connection));
        await connection.StartAsync(Token);
        await listener.Registered.WaitAsync(Patience, Token);
        return listener;
    }

    /// <summary>Waits until the setup's own events have gone through, so no signal of theirs arrives later.</summary>
    private Task SettledAsync() =>
        factory.Services.GetRequiredService<IDocumentStore>().WaitForNonStaleProjectionDataAsync(Patience);

    private HubConnection Connect(string cookies) =>
        new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, LivePath), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Headers["Cookie"] = cookies;
            })
            .Build();

    private static Task Closed(HubConnection connection)
    {
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        connection.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };
        return closed.Task;
    }

    /// <summary>
    /// Counts the bare signals one connection hears after the ones that say it is registered, of which the inbox one
    /// comes last.
    /// </summary>
    private sealed class LiveListener : IAsyncDisposable
    {
        private readonly HubConnection connection;
        private readonly TaskCompletionSource registered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource inboxChanged = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource storageChanged = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource feedChanged = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource alertsChanged = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int inboxSignals;
        private int feedSignals;

        public LiveListener(HubConnection connection, Task closed)
        {
            this.connection = connection;
            Closed = closed;
            connection.On(PlayerHub.FeedChangedMethod, () =>
            {
                if (!registered.Task.IsCompleted)
                {
                    return;
                }

                Interlocked.Increment(ref feedSignals);
                feedChanged.TrySetResult();
            });
            connection.On(PlayerHub.StorageChangedMethod, () =>
            {
                if (registered.Task.IsCompleted)
                {
                    storageChanged.TrySetResult();
                }
            });
            connection.On(PlayerHub.AlertsChangedMethod, () =>
            {
                if (registered.Task.IsCompleted)
                {
                    alertsChanged.TrySetResult();
                }
            });
            connection.On(PlayerHub.InboxChangedMethod, () =>
            {
                if (registered.TrySetResult())
                {
                    return;
                }

                Interlocked.Increment(ref inboxSignals);
                inboxChanged.TrySetResult();
            });
        }

        public Task Registered => registered.Task;

        public Task InboxChanged => inboxChanged.Task;

        public Task StorageChanged => storageChanged.Task;

        public Task FeedChanged => feedChanged.Task;

        public Task AlertsChanged => alertsChanged.Task;

        public Task Closed { get; }

        public int InboxSignals => Volatile.Read(ref inboxSignals);

        public int FeedSignals => Volatile.Read(ref feedSignals);

        public ValueTask DisposeAsync() => connection.DisposeAsync();
    }
}
