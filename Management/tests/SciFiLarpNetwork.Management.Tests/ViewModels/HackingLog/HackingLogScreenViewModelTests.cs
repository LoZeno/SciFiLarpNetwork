using System.Net;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.HackingLog;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.HackingLog;

public sealed class HackingLogScreenViewModelTests
{
    [Fact]
    public async Task OpeningShowsTheEventTheApiChose()
    {
        var api = new FakeHackingLogApi();
        api.Add("Winter pad");
        api.Add(new FakeHackingLogEntry("Spring pad") { EventId = FakeHackingLogApi.EarlierEventId });

        var screen = await OpenAsync(api);

        Assert.Equal(("#2 Winter", "Datapad: Winter pad"), (screen.SelectedEvent?.DisplayName, screen.Entries.Single().Target));
    }

    [Theory]
    [InlineData("en", "Challenge failed", "#1 Kira", "Inbox: Bridge", "Military net · Tablet 3", "Difficulty: 5 · Character level: 3")]
    [InlineData("it", "Sfida fallita", "#1 Kira", "Casella di posta: Bridge", "Military net · Tablet 3", "Difficoltà: 5 · Livello del personaggio: 3")]
    public async Task RowSaysWhatHappened(string locale, string kind, string who, string target, string place, string levels)
    {
        var api = new FakeHackingLogApi();
        api.Add(new FakeHackingLogEntry("Bridge")
        {
            Kind = "challengeFailed",
            Target = "inbox",
            NetworkId = FakeHackingLogApi.MilitaryId,
            DeviceId = Guid.NewGuid(),
            DeviceName = "Tablet 3"
        });

        var row = (await OpenAsync(api, locale)).Entries.Single();

        Assert.Equal((kind, who, target, place, levels), (row.Kind, row.WhoActed, row.Target, row.Place, row.Levels));
    }

    [Fact]
    public async Task RowNamesTheGameMasterWhoActed()
    {
        var api = new FakeHackingLogApi();
        api.Add(new FakeHackingLogEntry("Bridge") { CharacterId = null, AdministratorName = "luna" });

        var screen = await OpenAsync(api);

        Assert.Equal("luna", screen.Entries.Single().WhoActed);
    }

    [Theory]
    [InlineData("en", "Why it failed: Time ran out", "Device: Unknown", "Plug: Spike")]
    [InlineData("it", "Perché è fallita: Tempo scaduto", "Dispositivo: Sconosciuto", "Spina: Spike")]
    public async Task SelectingAnEntryShowsItsDetails(string locale, params string[] expected)
    {
        var api = new FakeHackingLogApi();
        api.Add(new FakeHackingLogEntry("Bridge")
        {
            Kind = "challengeFailed",
            Failure = "outOfTime",
            DeviceId = Guid.NewGuid(),
            PlugName = "Spike"
        });
        var screen = await OpenAsync(api, locale);

        screen.SelectedEntry = screen.Entries[0];

        Assert.Subset(screen.Details.Select(line => $"{line.Label}: {line.Value}").ToHashSet(), expected.ToHashSet());
    }

    [Theory]
    [InlineData("en", "Encrypted", "Old level: 0 · New level: 4")]
    [InlineData("it", "Cifratura", "Livello precedente: 0 · Nuovo livello: 4")]
    public async Task EncryptionTellsItsOldAndNewLevel(string locale, string kind, string levels)
    {
        var api = new FakeHackingLogApi();
        api.Add(new FakeHackingLogEntry("Winter pad")
        {
            Kind = "itemEncrypted",
            Difficulty = null,
            CharacterLevel = null,
            OldLevel = 0,
            NewLevel = 4
        });

        var row = (await OpenAsync(api, locale)).Entries.Single();

        Assert.Equal((kind, levels), (row.Kind, row.Levels));
    }

    [Theory]
    [InlineData("en", "breachStarted", "Network breached")]
    [InlineData("en", "breachEnded", "Breach ended")]
    [InlineData("en", "storyChanged", "Story changed")]
    [InlineData("en", "storyPutBack", "Story put back")]
    [InlineData("en", "alertRaised", "Breach noticed")]
    [InlineData("it", "alertRaised", "Violazione notata")]
    [InlineData("en", "challengeNothingLeft", "Challenge won, but nothing was left to find")]
    [InlineData("en", "hackFound", "Hack tracked down")]
    [InlineData("it", "hackOriginFound", "Origine dell'attacco tracciata")]
    [InlineData("it", "breachStarted", "Rete violata")]
    [InlineData("it", "breachEnded", "Violazione terminata")]
    [InlineData("it", "storyChanged", "Notizia modificata")]
    [InlineData("en", "storyPlanted", "Story planted")]
    [InlineData("it", "storyPlanted", "Notizia falsa pubblicata")]
    [InlineData("en", "storyFlagged", "Story flagged as fake")]
    [InlineData("it", "storyFlagged", "Notizia segnalata come falsa")]
    [InlineData("en", "storyNotProvenFake", "Story checked, no proof found")]
    [InlineData("it", "storyNotProvenFake", "Notizia controllata, nessuna prova trovata")]
    [InlineData("en", "storyFlagRemoved", "Fake flag removed")]
    [InlineData("it", "storyFlagRemoved", "Segnalazione di notizia falsa tolta")]
    public async Task BreachEntryIsNamedInTheListAsInTheFilter(string locale, string kind, string label)
    {
        var api = new FakeHackingLogApi();
        api.Add(new FakeHackingLogEntry("Bridge") { Kind = kind });

        var screen = await OpenAsync(api, locale);

        Assert.Equal((label, label), (screen.Entries.Single().Kind,
            screen.KindOptions.Single(option => option.Value == kind).DisplayName));
    }

    [Fact]
    public async Task DetailsLeaveOutWhatTheEntryDoesNotHave()
    {
        var api = new FakeHackingLogApi();
        api.Add(new FakeHackingLogEntry("Bridge") { Difficulty = null, CharacterLevel = null });
        var screen = await OpenAsync(api);

        screen.SelectedEntry = screen.Entries[0];

        Assert.Equal(["Time", "What happened", "Who acted", "Target"], screen.Details.Select(line => line.Label));
    }

    [Fact]
    public async Task FiltersPagesAndSearchWorkTogether()
    {
        var api = new FakeHackingLogApi { PageSize = 1 };
        var wanted = new FakeHackingLogEntry("Bridge pad") { NetworkId = FakeHackingLogApi.CivilianId, Kind = "challengeFailed" };
        api.Add(wanted with { TargetName = "Bridge oldest" });
        api.Add(wanted);
        api.Add(wanted with { TargetName = "Engine" });
        api.Add(wanted with { NetworkId = null });
        api.Add(wanted with { Kind = "challengeStarted" });
        api.Add(wanted with { CharacterId = FakeHackingLogApi.VosId });
        api.Add(wanted with { Day = new DateOnly(2026, 12, 5) });
        api.Add(wanted with { EventId = FakeHackingLogApi.EarlierEventId });
        var screen = await OpenAsync(api);
        screen.SelectedDay = screen.Days[1];
        screen.SelectedNetwork = screen.Networks[1];
        screen.SelectedKind = screen.KindOptions[3];
        await ChooseCharacterAsync(screen, "Kira");
        screen.TargetSearch = "bridge";
        await screen.SearchCommand.ExecuteAsync();

        await screen.NextCommand.ExecuteAsync();

        Assert.Equal(("Page 2 of 2 (2 in total)", "Datapad: Bridge oldest"), (screen.PageText, screen.Entries.Single().Target));
    }

    [Fact]
    public async Task GameMastersFilterListsOnlyTheirEntries()
    {
        var api = new FakeHackingLogApi();
        api.Add("By Kira");
        api.Add(new FakeHackingLogEntry("By a game master") { CharacterId = null, AdministratorName = "luna" });
        var screen = await OpenAsync(api);

        screen.SelectedActor = screen.Actors.Single(actor => actor.DisplayName == "Game masters");

        Assert.Equal(["Datapad: By a game master"], screen.Entries.Select(entry => entry.Target));
    }

    [Fact]
    public async Task AllEventsListsEntriesOfEveryTime()
    {
        var api = new FakeHackingLogApi();
        api.Add("Winter pad");
        api.Add(new FakeHackingLogEntry("Between events") { EventId = null });
        var screen = await OpenAsync(api);

        screen.SelectedEvent = screen.Events[0];

        Assert.Equal(2, screen.Entries.Count);
    }

    [Fact]
    public async Task ChoosingAnotherEventOffersItsDaysAndForgetsTheOldDay()
    {
        var screen = await OpenAsync(new FakeHackingLogApi());
        screen.SelectedDay = screen.Days[1];

        screen.SelectedEvent = screen.Events.Single(option => option.Value == FakeHackingLogApi.EarlierEventId);

        Assert.Equal(((DateOnly?)null, (DateOnly?)new DateOnly(2026, 4, 10), 2),
            (screen.SelectedDay?.Value, screen.Days[^1].Value, screen.Days.Count));
    }

    [Fact]
    public async Task DisabledNetworksAreOfferedAndMarked()
    {
        var screen = await OpenAsync(new FakeHackingLogApi());

        Assert.Equal(["All networks", "Civilian net", "Military net (Disabled)"], screen.Networks.Select(option => option.DisplayName));
    }

    [Theory]
    [InlineData("Kira", "Characters found: 1. Choose one under “Who acted”.")]
    [InlineData("Nobody", "No character found.")]
    public async Task CharacterSearchSaysWhatItFound(string search, string expected)
    {
        var screen = await OpenAsync(new FakeHackingLogApi());
        screen.CharacterSearch = search;

        await screen.FindCharactersCommand.ExecuteAsync();

        Assert.Equal(expected, screen.CharacterSearchMessage);
    }

    [Fact]
    public async Task ArchivedCharacterCanBeChosen()
    {
        var screen = await OpenAsync(new FakeHackingLogApi());

        await ChooseCharacterAsync(screen, "Ruk");

        Assert.Equal("#3 Ruk — Ann (Archived)", screen.SelectedActor?.DisplayName);
    }

    [Fact]
    public async Task CharacterSearchWithMoreMatchesThanListedSaysSo()
    {
        var screen = await OpenAsync(new FakeHackingLogApi { CharacterPageSize = 1 });
        screen.CharacterSearch = "k";

        await screen.FindCharactersCommand.ExecuteAsync();

        Assert.Equal("Only the first 1 matches are shown. Type more of the name, or the number.", screen.CharacterSearchMessage);
    }

    [Fact]
    public void FiltersWaitForTheFirstLoad()
    {
        var screen = Create(new FakeHackingLogApi { LogDelay = new TaskCompletionSource().Task });
        _ = screen.LoadAsync();

        screen.SelectedKind = screen.KindOptions[3];

        Assert.Equal((false, null), (screen.CanFilter, screen.SelectedKind?.Value));
    }

    [Fact]
    public async Task SearchWaitsForReloadAfterAFailedFirstLoad()
    {
        var screen = await OpenAsync(new FakeHackingLogApi { ReadFailure = new HttpRequestException("Refused.") });

        Assert.Equal((false, false, true),
            (screen.SearchCommand.CanExecute(null), screen.ClearFiltersCommand.CanExecute(null), screen.ReloadCommand.CanExecute(null)));
    }

    [Fact]
    public async Task ReloadAfterAFailedFirstLoadOpensTheWholeScreen()
    {
        var api = new FakeHackingLogApi { ReadFailure = new HttpRequestException("Refused.") };
        var screen = await OpenAsync(api);
        api.ReadFailure = null;

        await screen.ReloadCommand.ExecuteAsync();

        Assert.Equal((true, FakeHackingLogApi.LiveHref, 3), (screen.CanFilter, api.ListeningTo, screen.Networks.Count));
    }

    [Fact]
    public void ChangingTheLanguageDuringTheFirstLoadStillOpensTheWholeScreen()
    {
        // Without a context each load goes on inside its own SetResult, so they end in a known order.
        SynchronizationContext.SetSynchronizationContext(null);
        var first = new TaskCompletionSource();
        var second = new TaskCompletionSource();
        var api = new FakeHackingLogApi { LogDelay = first.Task };
        var screen = Create(api);
        _ = screen.LoadAsync();
        api.LogDelay = second.Task;
        screen.Locale = "it";

        first.SetResult();
        second.SetResult();

        Assert.Equal((null, FakeHackingLogApi.LiveHref, 3), (screen.StatusMessage, api.ListeningTo, screen.Networks.Count));
    }

    [Fact]
    public async Task PagingAfterAFailedFilterLoadUsesTheFiltersOnScreen()
    {
        var api = new FakeHackingLogApi { PageSize = 1 };
        api.Add(new FakeHackingLogEntry("Failed") { Kind = "challengeFailed" });
        api.Add("Started");
        api.Add("Started later");
        var screen = await OpenAsync(api);
        WithFailingRequests(api, () => screen.SelectedKind = screen.KindOptions[3]);

        await screen.NextCommand.ExecuteAsync();

        Assert.Equal("Datapad: Failed", screen.Entries.Single().Target);
    }

    [Fact]
    public async Task ChangingTheLanguageAfterAFailedFilterLoadUsesTheFiltersOnScreen()
    {
        var api = new FakeHackingLogApi();
        api.Add(new FakeHackingLogEntry("Failed") { Kind = "challengeFailed" });
        api.Add("Started");
        var screen = await OpenAsync(api);
        WithFailingRequests(api, () => screen.SelectedKind = screen.KindOptions[3]);

        screen.Locale = "it";

        Assert.Equal("Datapad: Failed", screen.Entries.Single().Target);
    }

    [Fact]
    public async Task CharacterFilteredOnStaysChosenAfterAnotherSearch()
    {
        var screen = await OpenAsync(new FakeHackingLogApi());
        await ChooseCharacterAsync(screen, "Kira");
        screen.CharacterSearch = "Vos";

        await screen.FindCharactersCommand.ExecuteAsync();

        Assert.Equal((FakeHackingLogApi.KiraId, 4), (screen.SelectedActor?.Value?.CharacterId, screen.Actors.Count));
    }

    [Fact]
    public async Task ClearFiltersGoesBackToTheWholeDefaultEvent()
    {
        var api = new FakeHackingLogApi();
        var screen = await OpenAsync(api);
        screen.SelectedEvent = screen.Events[0];
        screen.SelectedNetwork = screen.Networks[1];
        screen.SelectedKind = screen.KindOptions[1];
        screen.TargetSearch = "bridge";
        await ChooseCharacterAsync(screen, "Kira");

        await screen.ClearFiltersCommand.ExecuteAsync();

        Assert.Equal((0, "#2 Winter", "All networks"),
            (api.LastQuery.Count, screen.SelectedEvent?.DisplayName, screen.SelectedNetwork?.DisplayName));
    }

    [Fact]
    public async Task OpenedForADatapadListsOnlyItsEntries()
    {
        var api = new FakeHackingLogApi();
        var datapadId = Guid.NewGuid();
        api.Add("Another pad");
        api.Add(new FakeHackingLogEntry("Captain's log") { DatapadId = datapadId, EventId = FakeHackingLogApi.EarlierEventId });

        var screen = await OpenAsync(api, datapad: Datapad(datapadId));

        Assert.Equal(("Datapad: Captain's log", "Only the datapad “Captain's log” and what is in it."),
            (screen.Entries.Single().Target, screen.FilterNote));
    }

    [Fact]
    public async Task DatapadStaysFilteredWhenAnotherFilterIsAdded()
    {
        var api = new FakeHackingLogApi();
        var datapadId = Guid.NewGuid();
        api.Add(new FakeHackingLogEntry("Captain's log") { DatapadId = datapadId });
        api.Add("Another pad");
        var screen = await OpenAsync(api, datapad: Datapad(datapadId));

        screen.SelectedKind = screen.KindOptions[1];

        Assert.Equal(["Datapad: Captain's log"], screen.Entries.Select(entry => entry.Target));
    }

    [Fact]
    public async Task ShowBreachListsEveryEntryOfTheBreach()
    {
        var api = new FakeHackingLogApi();
        var breachId = Guid.NewGuid();
        api.Add(new FakeHackingLogEntry("First") { BreachId = breachId });
        api.Add("Unrelated");
        api.Add(new FakeHackingLogEntry("Second") { BreachId = breachId, Kind = "challengeFailed" });
        var screen = await OpenAsync(api);
        screen.SelectedKind = screen.KindOptions[3];
        screen.SelectedEntry = screen.Entries.Single();

        await screen.ShowBreachCommand.ExecuteAsync();

        Assert.Equal(["Datapad: Second", "Datapad: First"], screen.Entries.Select(entry => entry.Target));
    }

    [Fact]
    public async Task ShowBreachNeedsAnEntryOfABreach()
    {
        var api = new FakeHackingLogApi();
        api.Add("No breach");
        var screen = await OpenAsync(api);

        screen.SelectedEntry = screen.Entries[0];

        Assert.False(screen.ShowBreachCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("en", "The log has no entries yet.")]
    [InlineData("it", "Il registro non ha ancora voci.")]
    public async Task EmptyLogSaysSo(string locale, string expected)
    {
        var screen = await OpenAsync(new FakeHackingLogApi { HasEvents = false }, locale);

        Assert.Equal(expected, screen.Placeholder);
    }

    [Fact]
    public async Task FiltersThatMatchNothingSaySo()
    {
        var api = new FakeHackingLogApi();
        api.Add("Bridge");
        var screen = await OpenAsync(api);
        screen.TargetSearch = "engine";

        await screen.SearchCommand.ExecuteAsync();

        Assert.Equal("No results found.", screen.Placeholder);
    }

    [Fact]
    public async Task FilteringAwayTheSelectedEntryClosesItsDetails()
    {
        var api = new FakeHackingLogApi();
        api.Add("Bridge");
        var screen = await OpenAsync(api);
        screen.SelectedEntry = screen.Entries[0];

        screen.SelectedKind = screen.KindOptions[2];

        Assert.Equal((null, false), (screen.SelectedEntry, screen.HasDetails));
    }

    [Fact]
    public async Task SlowerAnswerForEarlierFiltersIsNotShown()
    {
        var api = new FakeHackingLogApi();
        api.Add("Started");
        api.Add(new FakeHackingLogEntry("Failed") { Kind = "challengeFailed" });
        var screen = await OpenAsync(api);
        var slow = new TaskCompletionSource();
        api.LogDelay = slow.Task;
        screen.SelectedKind = screen.KindOptions[1];
        api.LogDelay = Task.CompletedTask;
        screen.SelectedKind = screen.KindOptions[3];

        slow.SetResult();

        Assert.Equal(["Datapad: Failed"], screen.Entries.Select(entry => entry.Target));
    }

    [Fact]
    public async Task LateFailureForEarlierFiltersIsNotShown()
    {
        var api = new FakeHackingLogApi();
        var screen = await OpenAsync(api);

        FailEarlierFiltersAfterLaterOnesLoaded(api, screen, new HttpRequestException("Too slow"));

        Assert.Null(screen.StatusMessage);
    }

    [Fact]
    public async Task LateFailureForEarlierFiltersStillReportsAnEndedSession()
    {
        var api = new FakeHackingLogApi();
        var screen = await OpenAsync(api);
        var hasExpired = false;
        screen.SessionExpired += (_, _) => hasExpired = true;

        FailEarlierFiltersAfterLaterOnesLoaded(api, screen,
            new ManagementApiException("errors.unauthorized", HttpStatusCode.Unauthorized));

        Assert.True(hasExpired);
    }

    [Fact]
    public async Task ChangingTheLanguageKeepsFiltersAndTheOpenEntry()
    {
        var api = new FakeHackingLogApi();
        api.Add(new FakeHackingLogEntry("Bridge") { NetworkId = FakeHackingLogApi.CivilianId });
        var screen = await OpenAsync(api);
        screen.SelectedNetwork = screen.Networks[1];
        screen.SelectedKind = screen.KindOptions[1];
        screen.SelectedEntry = screen.Entries[0];

        screen.Locale = "it";

        Assert.Equal(("Civilian net", "Sfida iniziata", "Sfida iniziata", "Chi ha agito"),
            (screen.SelectedNetwork?.DisplayName, screen.SelectedKind?.DisplayName, screen.SelectedEntry?.Kind, screen.Details[2].Label));
    }

    private static HackingLogDatapad Datapad(Guid id) =>
        new(id, "Captain's log", $"{FakeHackingLogApi.LogHref}?allEvents=true&datapadId={id:D}");

    private static async Task ChooseCharacterAsync(HackingLogScreenViewModel screen, string name)
    {
        screen.CharacterSearch = name;
        await screen.FindCharactersCommand.ExecuteAsync();
        screen.SelectedActor = screen.Actors.Single(actor => actor.DisplayName.Contains(name, StringComparison.Ordinal));
    }

    /// <summary>Runs <paramref name="action"/> while every request fails.</summary>
    private static void WithFailingRequests(FakeHackingLogApi api, Action action)
    {
        api.ReadFailure = new HttpRequestException("Refused.");
        action();
        api.ReadFailure = null;
    }

    private static HackingLogScreenViewModel Create(
        FakeHackingLogApi api, string locale = "en", HackingLogDatapad? datapad = null) =>
        new(api, new JsonLocalizer(), "http://localhost/api", locale, FakeHackingLogApi.LogHref, datapad);

    private static void FailEarlierFiltersAfterLaterOnesLoaded(
        FakeHackingLogApi api, HackingLogScreenViewModel screen, Exception failure)
    {
        // Without a context the earlier load goes on inside SetException, so it has ended when this returns.
        SynchronizationContext.SetSynchronizationContext(null);
        var slow = new TaskCompletionSource();
        api.LogDelay = slow.Task;
        screen.SelectedKind = screen.KindOptions[1];
        api.LogDelay = Task.CompletedTask;
        screen.SelectedKind = screen.KindOptions[3];
        slow.SetException(failure);
    }

    private static async Task<HackingLogScreenViewModel> OpenAsync(
        FakeHackingLogApi api, string locale = "en", HackingLogDatapad? datapad = null)
    {
        var screen = Create(api, locale, datapad);
        await screen.LoadAsync();
        return screen;
    }
}
