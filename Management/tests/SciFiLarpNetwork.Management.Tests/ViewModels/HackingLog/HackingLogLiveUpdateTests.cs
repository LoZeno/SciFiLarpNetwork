using System.Net;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.HackingLog;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.HackingLog;

public sealed class HackingLogLiveUpdateTests
{
    [Fact]
    public async Task NewEntryAppearsFirst()
    {
        var api = new FakeHackingLogApi();
        api.Add("Old");
        var screen = await OpenAsync(api);
        api.Add("New");

        await api.AnnounceAsync();

        Assert.Equal(["Datapad: New", "Datapad: Old"], screen.Entries.Select(entry => entry.Target));
    }

    [Fact]
    public async Task NewEntryKeepsTheSelectedEntryAndTheFilters()
    {
        var api = new FakeHackingLogApi();
        var old = new FakeHackingLogEntry("Old") { NetworkId = FakeHackingLogApi.CivilianId };
        api.Add(old);
        var screen = await OpenAsync(api);
        screen.SelectedNetwork = screen.Networks[1];
        screen.SelectedEntry = screen.Entries[0];
        api.Add(new FakeHackingLogEntry("New") { NetworkId = FakeHackingLogApi.CivilianId });
        api.Add("Elsewhere");

        await api.AnnounceAsync();

        Assert.Equal((2, old.Id, "Civilian net"), (screen.Entries.Count, screen.SelectedEntry?.EntryId, screen.SelectedNetwork?.DisplayName));
    }

    [Fact]
    public async Task DetailsStayOpenWhenNewEntriesPushTheEntryOffThePage()
    {
        var api = new FakeHackingLogApi { PageSize = 1 };
        api.Add("Old");
        var screen = await OpenAsync(api);
        screen.SelectedEntry = screen.Entries[0];
        api.Add("New");

        await api.AnnounceAsync();

        Assert.Equal(("Datapad: New", "Datapad: Old"), (screen.Entries.Single().Target, screen.Details[3].Value));
    }

    [Fact]
    public async Task LaterPageIsLeftAlone()
    {
        var api = new FakeHackingLogApi { PageSize = 1 };
        api.Add("Oldest");
        api.Add("Old");
        var screen = await OpenAsync(api);
        await screen.NextCommand.ExecuteAsync();
        api.Add("New");

        await api.AnnounceAsync();

        Assert.Equal("Datapad: Oldest", screen.Entries.Single().Target);
    }

    [Fact]
    public async Task NewEntryDoesNotDropATypedSearch()
    {
        var api = new FakeHackingLogApi();
        var screen = await OpenAsync(api);
        screen.TargetSearch = "bri";
        api.Add("New");

        await api.AnnounceAsync();

        Assert.Equal("bri", screen.TargetSearch);
    }

    [Fact]
    public async Task NewEntryAfterAFailedFilterLoadUsesTheFiltersOnScreen()
    {
        var api = new FakeHackingLogApi();
        api.Add(new FakeHackingLogEntry("Failed") { Kind = "challengeFailed" });
        var screen = await OpenAsync(api);
        api.ReadFailure = new HttpRequestException("Refused.");
        screen.SelectedKind = screen.KindOptions[3];
        api.ReadFailure = null;
        api.Add("Started");

        await api.AnnounceAsync();

        Assert.Equal((null, "Datapad: Failed"), (screen.StatusMessage, screen.Entries.Single().Target));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NewEntryDuringAFailingFilterLoadLeavesNoErrorOnceTheFiltersAreLoaded(bool retryIsSlow)
    {
        // Without a context each load goes on inside its own SetResult or SetException, so they end in a known order.
        SynchronizationContext.SetSynchronizationContext(null);
        var api = new FakeHackingLogApi();
        var screen = await OpenAsync(api);
        var failing = new TaskCompletionSource();
        var retry = new TaskCompletionSource();
        api.LogDelay = failing.Task;
        screen.SelectedKind = screen.KindOptions[3];
        await api.AnnounceAsync();
        api.LogDelay = retryIsSlow ? retry.Task : Task.CompletedTask;

        failing.SetException(new HttpRequestException("Too slow"));
        retry.SetResult();

        Assert.Null(screen.StatusMessage);
    }

    [Fact]
    public async Task ReconnectingLoadsWhatWasMissedAndRemovesTheNote()
    {
        var api = new FakeHackingLogApi();
        var screen = await OpenAsync(api);
        await api.LoseConnectionAsync(stillRetrying: true);
        api.Add("Missed");

        await api.ReconnectAsync();

        Assert.Equal((1, false), (screen.Entries.Count, screen.HasLiveUpdatesNote));
    }

    [Theory]
    [InlineData("en", "Live updates are not available, so new entries appear only when you choose Reload.")]
    [InlineData("it", "Gli aggiornamenti in tempo reale non sono disponibili: le nuove voci compaiono solo quando scegli Ricarica.")]
    public async Task MissingLiveUpdatesAreExplained(string locale, string expected)
    {
        var screen = await OpenAsync(new FakeHackingLogApi { ListenFailure = new HttpRequestException("Refused.") }, locale);

        Assert.Equal(expected, screen.LiveUpdatesNote);
    }

    [Fact]
    public async Task ReloadButtonWorksWithoutLiveUpdates()
    {
        var api = new FakeHackingLogApi { ListenFailure = new HttpRequestException("Refused.") };
        var screen = await OpenAsync(api);
        api.Add("New");

        await screen.ReloadCommand.ExecuteAsync();

        Assert.Single(screen.Entries);
    }

    [Fact]
    public async Task LiveReloadRefusedBecauseTheSessionEndedReportsIt()
    {
        var api = new FakeHackingLogApi();
        var screen = await OpenAsync(api);
        var hasExpired = false;
        screen.SessionExpired += (_, _) => hasExpired = true;
        api.ReadFailure = new ManagementApiException("errors.unauthorized", HttpStatusCode.Unauthorized);

        await api.AnnounceAsync();

        Assert.True(hasExpired);
    }

    [Fact]
    public async Task ClosingTheScreenStopsListening()
    {
        var api = new FakeHackingLogApi();
        var screen = await OpenAsync(api);
        var listenedTo = api.ListeningTo;

        screen.Dispose();

        Assert.Equal((FakeHackingLogApi.LiveHref, null), (listenedTo, api.ListeningTo));
    }

    private static async Task<HackingLogScreenViewModel> OpenAsync(FakeHackingLogApi api, string locale = "en")
    {
        var screen = new HackingLogScreenViewModel(api, new JsonLocalizer(), "http://localhost/api", locale, FakeHackingLogApi.LogHref);
        await screen.LoadAsync();
        return screen;
    }
}
