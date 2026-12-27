using SciFiLarpNetwork.Management.Tests.TestDoubles;
using static SciFiLarpNetwork.Management.Tests.ViewModels.WorkbenchProducts.WorkbenchProductScreenViewModelTests;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.WorkbenchProducts;

public sealed class WorkbenchProductLiveUpdateTests
{
    [Fact]
    public async Task ProductMadeWhileTheListIsOpenAppears()
    {
        var api = new FakeWorkbenchProductApi();
        var screen = await OpenAsync(api);
        api.Add("Calm drops");

        await api.AnnounceAsync();

        Assert.Equal(["Calm drops"], Names(screen));
    }

    [Fact]
    public async Task ReloadKeepsThePageShown()
    {
        var api = ApiWithThreeWaiting();
        var screen = await OpenAsync(api);
        await screen.NextPageCommand.ExecuteAsync();
        api.Add("Product 4");

        await api.AnnounceAsync();

        Assert.Equal("Page 2 of 2 (4 in total)", screen.PageText);
    }

    [Theory]
    [InlineData("en", "1 selected product changed or left this page, so it is no longer selected.")]
    [InlineData("it", "1 prodotto selezionato è cambiato o non è più in questa pagina, quindi non è più selezionato.")]
    public async Task ProductPrintedBySomeoneElseLeavesTheSelectionWithANote(string locale, string expected)
    {
        var api = ApiWithThreeWaiting();
        var screen = await OpenAsync(api, locale: locale);
        SelectFirst(screen, 2);
        api.Products[0].State = "printed";

        await api.AnnounceAsync();

        Assert.Equal(expected, screen.SelectionNote);
    }

    [Fact]
    public async Task RestOfTheSelectionStillPrintsAfterSomeoneElsePrintedOne()
    {
        var api = ApiWithThreeWaiting();
        var screen = await OpenAsync(api);
        SelectFirst(screen, 2);
        api.Products[0].State = "printed";
        await api.AnnounceAsync();

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal([api.Products[1].Id], PrintedIds(api));
    }

    [Fact]
    public async Task ProductMovedToTheNextPageLeavesTheSelectionWithANote()
    {
        var api = ApiWithThreeWaiting();
        var screen = await OpenAsync(api);
        SelectFirst(screen, 2);
        api.Add("Product 4");

        await api.AnnounceAsync();

        Assert.Equal((1, true), (screen.SelectedProducts.Count, screen.HasSelectionNote));
    }

    [Fact]
    public async Task RestOfTheSelectionStillPrintsAfterOneMovedToTheNextPage()
    {
        var api = ApiWithThreeWaiting();
        var screen = await OpenAsync(api);
        SelectFirst(screen, 2);
        api.Add("Product 4");
        await api.AnnounceAsync();

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal([api.Products[1].Id], PrintedIds(api));
    }

    [Fact]
    public async Task ASecondReloadKeepsTheNote()
    {
        var api = ApiWithThreeWaiting();
        var screen = await OpenAsync(api);
        SelectFirst(screen, 1);
        api.Products[0].State = "printed";
        await api.AnnounceAsync();

        await api.AnnounceAsync();

        Assert.True(screen.HasSelectionNote);
    }

    [Fact]
    public async Task OwnPrintDoesNotCountAsDropped()
    {
        var api = ApiWithThreeWaiting();
        var screen = await OpenAsync(api);
        SelectFirst(screen, 2);
        await screen.PrintCommand.ExecuteAsync();

        await api.AnnounceAsync();

        Assert.False(screen.HasSelectionNote);
    }

    [Theory]
    [InlineData("en", "The cards may already be made. Show all products. If yours are printed, select them and choose Reprint.")]
    [InlineData("it", "I cartellini potrebbero essere già stati creati. Mostra tutti i prodotti. Se i tuoi sono stampati, selezionali e scegli Ristampa.")]
    public async Task PrintWhoseAnswerWasLostPointsToReprintAfterTheReload(string locale, string expected)
    {
        var api = ApiWithThreeWaiting();
        api.LostAnswers.Add("print-products");
        var screen = await OpenAsync(api, locale: locale);
        SelectFirst(screen, 1);
        await screen.PrintCommand.ExecuteAsync();

        await api.AnnounceAsync();

        Assert.EndsWith(expected, screen.StatusMessage, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, "The network service is unavailable")]
    [InlineData(false, null)]
    public async Task FailedLiveReloadIsExplainedInTheNoteUntilOneSucceeds(bool stillFails, string? expected)
    {
        var api = new FakeWorkbenchProductApi();
        var screen = await OpenAsync(api);
        api.LoadFailure = new HttpRequestException("Refused.");
        await api.AnnounceAsync();
        api.LoadFailure = stillFails ? api.LoadFailure : null;

        await api.AnnounceAsync();

        Assert.Equal(expected, screen.LiveUpdatesNote);
    }

    [Fact]
    public async Task FailedLiveReloadKeepsTheStatusMessage()
    {
        var api = ApiWithThreeWaiting();
        var screen = await OpenAsync(api);
        SelectFirst(screen, 1);
        await screen.PrintCommand.ExecuteAsync();
        var status = screen.StatusMessage;
        api.LoadFailure = new HttpRequestException("Refused.");

        await api.AnnounceAsync();

        Assert.Equal(status, screen.StatusMessage);
    }

    [Fact]
    public async Task AnnouncementDuringAConfirmationIsShownWhenItCloses()
    {
        var api = ApiWithThreeWaiting();
        var screen = await OpenAsync(api, new FakeWorkbenchProductDialogs
        {
            ConfirmResult = false,
            OnConfirm = () =>
            {
                api.Add("Product 4");
                return api.AnnounceAsync();
            }
        });
        SelectFirst(screen, 1);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(["Product 4", "Product 3"], Names(screen));
    }

    [Fact]
    public async Task ReconnectingReloadsTheList()
    {
        var api = new FakeWorkbenchProductApi();
        var screen = await OpenAsync(api);
        await api.LoseConnectionAsync(stillRetrying: true);
        api.Add("Calm drops");

        await api.ReconnectAsync();

        Assert.Equal((1, false), (screen.Products.Count, screen.HasLiveUpdatesNote));
    }

    [Theory]
    [InlineData("en", "Live updates are not available, so new products appear only when the list is loaded again.")]
    [InlineData("it", "Gli aggiornamenti in tempo reale non sono disponibili: i nuovi prodotti compaiono solo quando l'elenco viene ricaricato.")]
    public async Task MissingLiveUpdatesAreExplained(string locale, string expected)
    {
        var api = new FakeWorkbenchProductApi { ListenFailure = new HttpRequestException("Refused.") };

        var screen = await OpenAsync(api, locale: locale);

        Assert.Equal(expected, screen.LiveUpdatesNote);
    }

    [Fact]
    public async Task ReloadListensAgainAfterTheConnectionWasLostForGood()
    {
        var api = new FakeWorkbenchProductApi();
        var screen = await OpenAsync(api);
        await api.LoseConnectionAsync(stillRetrying: false);

        await screen.ReloadCommand.ExecuteAsync();

        Assert.Equal(FakeWorkbenchProductApi.LiveHref, api.ListeningTo);
    }

    [Fact]
    public async Task ClosingTheScreenStopsListening()
    {
        var api = new FakeWorkbenchProductApi();
        var screen = await OpenAsync(api);

        screen.Dispose();

        Assert.Null(api.ListeningTo);
    }

    private static IEnumerable<Guid> PrintedIds(FakeWorkbenchProductApi api) =>
        api.Sent("print-products").Single().GetProperty("productIds").EnumerateArray().Select(id => id.GetGuid());
}
