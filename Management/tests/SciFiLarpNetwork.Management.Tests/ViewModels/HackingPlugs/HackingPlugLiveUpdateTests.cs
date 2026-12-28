using System.Net;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.HackingPlugs;

public sealed class HackingPlugLiveUpdateTests
{
    private readonly FakeHackingPlugDialogs _dialogs = new();

    [Fact]
    public async Task UseSpentByAPlayerAppears()
    {
        var api = new FakeHackingPlugApi();
        var plug = api.Add("Spike");
        var screen = await OpenSelectedAsync(api);
        plug.RemainingUses = 1;
        plug.Uses.Add(("Kira", "inbox"));

        await api.AnnounceAsync();

        Assert.Equal(("1", "1", "Kira"),
            (screen.Plugs.Single().RemainingUses, screen.SelectedPlug?.RemainingUses, screen.Uses.Single().Character));
    }

    [Theory]
    [InlineData("en", false, "Spike (No code yet)")]
    [InlineData("it", false, "Spike (Ancora senza codice)")]
    [InlineData("en", true, "Spike")]
    public async Task PlugIsMarkedUntilItsCardIsPrinted(string locale, bool isPrinted, string expected)
    {
        var api = new FakeHackingPlugApi();
        var plug = api.Add("Spike");
        plug.HasCode = false;
        var screen = await OpenAsync(api, locale);
        plug.HasCode = isPrinted;

        await api.AnnounceAsync();

        Assert.Equal(expected, screen.Plugs.Single().Name);
    }

    [Fact]
    public async Task ChangeMadeWhileTheConnectionOpensAppears()
    {
        var api = new FakeHackingPlugApi();
        api.WhileConnecting = () => api.Add("Spike");

        var screen = await OpenAsync(api);

        Assert.Single(screen.Plugs);
    }

    [Fact]
    public async Task ReloadKeepsTheHistoryPageShown()
    {
        var api = new FakeHackingPlugApi { PageSize = 1 };
        var plug = api.Add("Spike");
        plug.Uses.AddRange([("Kira", "inbox"), ("Vos", "storage")]);
        var screen = await OpenSelectedAsync(api);
        await screen.NextUsesCommand.ExecuteAsync();
        plug.Uses.Insert(0, ("Tam", "inbox"));

        await api.AnnounceAsync();

        Assert.Equal(("Page 2 of 3 (3 in total)", "Kira"), (screen.UsesPageText, screen.Uses.Single().Character));
    }

    [Fact]
    public async Task ReloadKeepsTheStatusMessage()
    {
        var api = new FakeHackingPlugApi();
        api.Add("Spike");
        var screen = await OpenSelectedAsync(api);
        await screen.ToggleArchivedCommand.ExecuteAsync();

        await api.AnnounceAsync();

        Assert.Equal("Action completed.", screen.StatusMessage);
    }

    [Fact]
    public async Task ReloadDoesNotMarkTheScreenBusy()
    {
        var api = new FakeHackingPlugApi();
        var screen = await OpenAsync(api);
        var answer = new TaskCompletionSource();
        api.ListDelay = answer.Task;

        await api.AnnounceAsync();

        Assert.False(screen.IsBusy);
    }

    [Fact]
    public async Task PlugArchivedBySomeoneElseLeavesTheListAndTheSelection()
    {
        var api = new FakeHackingPlugApi();
        var plug = api.Add("Spike");
        plug.Uses.Add(("Kira", "inbox"));
        var screen = await OpenSelectedAsync(api);
        plug.IsArchived = true;

        await api.AnnounceAsync();

        Assert.Equal((0, null, 0), (screen.Plugs.Count, screen.SelectedPlug, screen.Uses.Count));
    }

    [Fact]
    public async Task ChangeDuringADialogIsShownWhenItCloses()
    {
        var api = new FakeHackingPlugApi();
        var screen = await OpenAsync(api);
        int? shownDuringTheDialog = null;
        _dialogs.OnEditor = async _ =>
        {
            api.Add("Spike");
            await api.AnnounceAsync();
            shownDuringTheDialog = screen.Plugs.Count;
        };

        await screen.NewCommand.ExecuteAsync();

        Assert.Equal((0, 1), (shownDuringTheDialog, screen.Plugs.Count));
    }

    [Fact]
    public async Task HistoryPageTheUserAsksForDuringAReloadIsShown()
    {
        var api = new FakeHackingPlugApi { PageSize = 1 };
        var plug = api.Add("Spike");
        plug.Uses.AddRange([("Kira", "inbox"), ("Vos", "storage")]);
        var screen = await OpenSelectedAsync(api);
        var list = new TaskCompletionSource();
        var history = new TaskCompletionSource();
        api.ListDelay = list.Task;
        api.UsesDelays[plug.Id] = history.Task;
        await api.AnnounceAsync();
        var next = screen.NextUsesCommand.ExecuteAsync();

        list.SetResult();
        history.SetResult();
        await next;

        Assert.Equal("Vos", screen.Uses.Single().Character);
    }

    [Fact]
    public async Task LiveHistoryLoadThatFailsAfterTheUsersPageIsShownStaysQuiet()
    {
        var api = new FakeHackingPlugApi { PageSize = 1 };
        var plug = api.Add("Spike");
        plug.Uses.AddRange([("Kira", "inbox"), ("Vos", "storage")]);
        var screen = await OpenSelectedAsync(api);
        var history = new TaskCompletionSource();
        api.UsesDelays[plug.Id] = history.Task;
        await api.AnnounceAsync();
        api.UsesDelays.Remove(plug.Id);
        await screen.NextUsesCommand.ExecuteAsync();

        history.SetException(new HttpRequestException("Refused."));

        Assert.Equal(("Vos", null), (screen.Uses.Single().Character, screen.UsesPlaceholder));
    }

    [Fact]
    public async Task ReconnectingReloadsTheListAndRemovesTheNote()
    {
        var api = new FakeHackingPlugApi();
        var screen = await OpenAsync(api);
        await api.LoseConnectionAsync(stillRetrying: true);
        api.Add("Spike");

        await api.ReconnectAsync();

        Assert.Equal((1, false), (screen.Plugs.Count, screen.HasLiveUpdatesNote));
    }

    [Theory]
    [InlineData("en", "The network service is unavailable")]
    [InlineData("it", "Il servizio di rete non è disponibile")]
    public async Task FailedLiveReloadIsExplainedInTheNote(string locale, string expected)
    {
        var api = new FakeHackingPlugApi();
        var screen = await OpenAsync(api, locale);
        api.ReadFailure = new HttpRequestException("Refused.");

        await api.AnnounceAsync();

        Assert.Equal((expected, true), (screen.LiveUpdatesNote, screen.HasLiveUpdatesNote));
    }

    [Fact]
    public async Task NextSuccessfulLiveReloadClearsTheFailure()
    {
        var api = new FakeHackingPlugApi();
        var screen = await OpenAsync(api);
        api.ReadFailure = new HttpRequestException("Refused.");
        await api.AnnounceAsync();
        api.ReadFailure = null;

        await api.AnnounceAsync();

        Assert.False(screen.HasLiveUpdatesNote);
    }

    [Fact]
    public async Task ReloadButtonClearsTheFailureOfALiveReload()
    {
        var api = new FakeHackingPlugApi();
        var screen = await OpenAsync(api);
        api.ReadFailure = new HttpRequestException("Refused.");
        await api.AnnounceAsync();
        api.ReadFailure = null;

        await screen.ReloadCommand.ExecuteAsync();

        Assert.False(screen.HasLiveUpdatesNote);
    }

    [Fact]
    public async Task LiveReloadRefusedBecauseTheSessionEndedReportsIt()
    {
        var api = new FakeHackingPlugApi();
        var screen = await OpenAsync(api);
        var hasExpired = false;
        screen.SessionExpired += (_, _) => hasExpired = true;
        api.ReadFailure = new ManagementApiException("errors.unauthorized", HttpStatusCode.Unauthorized);

        await api.AnnounceAsync();

        Assert.True(hasExpired);
    }

    [Theory]
    [InlineData("en", "Live updates are not available, so the uses players spend appear only when you choose Reload.")]
    [InlineData("it", "Gli aggiornamenti in tempo reale non sono disponibili: gli usi spesi dai giocatori compaiono solo quando scegli Ricarica.")]
    public async Task MissingLiveUpdatesAreExplained(string locale, string expected)
    {
        var screen = await OpenAsync(new FakeHackingPlugApi { ListenFailure = new HttpRequestException("Refused.") }, locale);

        Assert.Equal(expected, screen.LiveUpdatesNote);
    }

    [Fact]
    public async Task ReloadButtonWorksWithoutLiveUpdates()
    {
        var api = new FakeHackingPlugApi { ListenFailure = new HttpRequestException("Refused.") };
        var screen = await OpenAsync(api);
        api.Add("Spike");

        await screen.ReloadCommand.ExecuteAsync();

        Assert.Single(screen.Plugs);
    }

    [Fact]
    public async Task ReloadButtonListensAgainAfterTheConnectionWasLostForGood()
    {
        var api = new FakeHackingPlugApi();
        var screen = await OpenAsync(api);
        await api.LoseConnectionAsync(stillRetrying: false);

        await screen.ReloadCommand.ExecuteAsync();

        Assert.Equal((FakeHackingPlugApi.LiveHref, false), (api.ListeningTo, screen.HasLiveUpdatesNote));
    }

    [Fact]
    public async Task ClosingTheScreenStopsListening()
    {
        var api = new FakeHackingPlugApi();
        var screen = await OpenAsync(api);

        screen.Dispose();

        Assert.Null(api.ListeningTo);
    }

    private async Task<HackingPlugScreenViewModel> OpenAsync(FakeHackingPlugApi api, string locale = "en")
    {
        var screen = new HackingPlugScreenViewModel(api, new JsonLocalizer(), _dialogs, "http://localhost/api", locale,
            FakeHackingPlugApi.PlugsHref);
        await screen.LoadAsync();
        return screen;
    }

    private async Task<HackingPlugScreenViewModel> OpenSelectedAsync(FakeHackingPlugApi api)
    {
        var screen = await OpenAsync(api);
        screen.SelectedPlug = screen.Plugs[0];
        return screen;
    }
}
