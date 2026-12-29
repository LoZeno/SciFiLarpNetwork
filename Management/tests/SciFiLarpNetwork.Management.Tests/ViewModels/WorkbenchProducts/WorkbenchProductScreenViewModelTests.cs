using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.ViewModels.WorkbenchProducts;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.WorkbenchProducts;

public sealed class WorkbenchProductScreenViewModelTests
{
    [Fact]
    public async Task OnlyWaitingProductsAreListedAtFirst()
    {
        var api = new FakeWorkbenchProductApi();
        api.Add("Calm drops");
        api.Add("Sleeping gas", state: "printed");

        var screen = await OpenAsync(api);

        Assert.Equal(["Calm drops"], Names(screen));
    }

    [Theory]
    [InlineData("en", "biochemistryLab", "Biochemistry lab", "Waiting")]
    [InlineData("it", "biochemistryLab", "Laboratorio biochimico", "In attesa")]
    [InlineData("en", "medicalChemistryLab", "Medical chemistry lab", "Waiting")]
    [InlineData("it", "medicalChemistryLab", "Laboratorio di chimica medica", "In attesa")]
    [InlineData("en", "technicalWorkbench", "Technical workbench", "Waiting")]
    [InlineData("it", "technicalWorkbench", "Banco tecnico", "In attesa")]
    public async Task RowNamesTheWorkbenchAndTheState(string locale, string madeAt, string workbench, string state)
    {
        var api = new FakeWorkbenchProductApi();
        api.Add("Calm drops", workbench: madeAt);

        var screen = await OpenAsync(api, locale: locale);

        Assert.Equal((workbench, state), (screen.Products[0].Workbench, screen.Products[0].State));
    }

    [Theory]
    [InlineData("en", "Cancelled")]
    [InlineData("it", "Annullato")]
    public async Task ShowAllListsClosedProductsToo(string locale, string expected)
    {
        var api = new FakeWorkbenchProductApi();
        api.Add("Calm drops", state: "cancelled");
        var screen = await OpenAsync(api, locale: locale);

        screen.ShowAll = true;

        Assert.Equal([expected], screen.Products.Select(product => product.State));
    }

    [Fact]
    public async Task PickupCodeFindsAPrintedProductWhileOnlyWaitingOnesAreListed()
    {
        var api = new FakeWorkbenchProductApi();
        api.Add("Calm drops");
        api.Add("Sleeping gas", "XYZ789", "printed");
        var screen = await OpenAsync(api);

        await FindAsync(screen, " xyz789 ");

        Assert.Equal(["Sleeping gas"], Names(screen));
    }

    [Fact]
    public async Task UnknownPickupCodeIsExplained()
    {
        var screen = await OpenAsync(new FakeWorkbenchProductApi());

        await FindAsync(screen, "XYZ789");

        Assert.Equal("No waiting or printed product has this pickup code.", screen.Placeholder);
    }

    [Fact]
    public async Task SwitchingTheListEndsTheSearch()
    {
        var api = new FakeWorkbenchProductApi();
        api.Add("Calm drops");
        api.Add("Sleeping gas", "XYZ789");
        var screen = await OpenAsync(api);
        await FindAsync(screen, "XYZ789");

        screen.ShowAll = true;

        Assert.Equal((2, ""), (screen.Products.Count, screen.PickupCodeText));
    }

    [Fact]
    public async Task ChangingPageClearsTheSelection()
    {
        var screen = await OpenAsync(ApiWithThreeWaiting());
        SelectFirst(screen, 1);

        await screen.NextPageCommand.ExecuteAsync();

        Assert.Empty(screen.SelectedProducts);
    }

    [Fact]
    public async Task PrintSendsTheSelectedProductsInListOrder()
    {
        var api = ApiWithThreeWaiting();
        var screen = await OpenAsync(api);
        screen.SelectedProducts.Add(screen.Products[1]);
        screen.SelectedProducts.Add(screen.Products[0]);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(
            [api.Products[0].Id, api.Products[1].Id],
            api.Sent("print-products").Single().GetProperty("productIds").EnumerateArray().Select(id => id.GetGuid()));
    }

    [Theory]
    [InlineData("en", 1, "Print 1 new card? The product becomes printed.")]
    [InlineData("en", 2, "Print 2 new cards? The products become printed.")]
    [InlineData("it", 1, "Stampare 1 nuovo cartellino? Il prodotto risulterà stampato.")]
    [InlineData("it", 2, "Stampare 2 nuovi cartellini? I prodotti risulteranno stampati.")]
    public async Task PrintConfirmationFitsTheCardCount(string locale, int count, string expected)
    {
        var dialogs = new FakeWorkbenchProductDialogs { ConfirmResult = false };
        var screen = await OpenAsync(ApiWithThreeWaiting(), dialogs, locale);
        SelectFirst(screen, count);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(expected, dialogs.LastConfirmation?.Message);
    }

    [Fact]
    public async Task DeclinedPrintSendsNothing()
    {
        var api = ApiWithThreeWaiting();
        var screen = await OpenAsync(api, new FakeWorkbenchProductDialogs { ConfirmResult = false });
        SelectFirst(screen, 1);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Empty(api.Submissions);
    }

    [Fact]
    public async Task PrintingTheLastPageShowsThePageBefore()
    {
        var screen = await OpenAsync(ApiWithThreeWaiting());
        await screen.NextPageCommand.ExecuteAsync();
        SelectFirst(screen, 1);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(["Product 3", "Product 2"], Names(screen));
    }

    [Fact]
    public async Task PrintedCardsAreOpenedEvenWhenTheReloadFails()
    {
        var api = ApiWithThreeWaiting();
        var dialogs = new FakeWorkbenchProductDialogs();
        var screen = await OpenAsync(api, dialogs);
        SelectFirst(screen, 1);
        api.LoadFailure = new HttpRequestException("offline");

        await screen.PrintCommand.ExecuteAsync();

        Assert.Single(dialogs.OpenedPdfs);
    }

    [Fact]
    public async Task CardsThatCannotBeOpenedPointToReprint()
    {
        var screen = await OpenAsync(ApiWithThreeWaiting(), new FakeWorkbenchProductDialogs { CanOpenPdf = false });
        SelectFirst(screen, 1);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(
            "The cards were made, but could not be opened. Show all products, select the printed ones and choose Reprint.",
            screen.StatusMessage);
    }

    [Fact]
    public async Task PrintThatTimesOutSaysThatCardsMayBeMade()
    {
        var api = ApiWithThreeWaiting();
        api.Failures["print-products"] = new TaskCanceledException("The request timed out.");
        var screen = await OpenAsync(api);
        SelectFirst(screen, 1);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Contains("may already be made", screen.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ListThatTimesOutSaysThatTheServiceIsUnavailable()
    {
        var api = ApiWithThreeWaiting();
        var screen = await OpenAsync(api);
        api.LoadFailure = new TaskCanceledException("The request timed out.");

        await screen.ReloadCommand.ExecuteAsync();

        Assert.Equal("The network service is unavailable", screen.StatusMessage);
    }

    [Fact]
    public async Task RefusedPrintDoesNotSayThatCardsMayBeMade()
    {
        var api = ApiWithThreeWaiting();
        api.Failures["print-products"] = new ManagementApiException("errors.productAlreadyPrinted", HttpStatusCode.Conflict);
        var screen = await OpenAsync(api);
        SelectFirst(screen, 1);

        await screen.PrintCommand.ExecuteAsync();

        Assert.DoesNotContain("may already be made", screen.StatusMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnansweredPrintIsResentWithTheSameIdentifier()
    {
        var api = ApiWithThreeWaiting();
        api.Failures["print-products"] = new HttpRequestException("The request was lost.");
        var screen = await OpenAsync(api);
        SelectFirst(screen, 1);
        await screen.PrintCommand.ExecuteAsync();

        await screen.PrintCommand.ExecuteAsync();

        var printIds = api.Sent("print-products").Select(body => body.GetProperty("printId").GetGuid()).ToArray();
        Assert.Equal((2, 1), (printIds.Length, printIds.Distinct().Count()));
    }

    [Fact]
    public async Task PrintIsNotOfferedWhenASelectedProductIsPrinted()
    {
        var api = new FakeWorkbenchProductApi();
        api.Add("Calm drops");
        api.Add("Sleeping gas", state: "printed");
        var screen = await OpenAsync(api);
        screen.ShowAll = true;

        SelectFirst(screen, 2);

        Assert.False(screen.PrintCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("en", "datapad", "Kind", "Datapad")]
    [InlineData("it", "datapad", "Tipo", "Datapad")]
    [InlineData("en", "item", "Kind", "Item")]
    [InlineData("it", "item", "Tipo", "Oggetto")]
    [InlineData("en", "substance", "Kind", "Substance")]
    [InlineData("it", "substance", "Tipo", "Sostanza")]
    public async Task RowNamesTheKindOfItsCard(string locale, string cardKind, string label, string expected)
    {
        var api = new FakeWorkbenchProductApi();
        api.Add("Tablet", cardKind: cardKind);

        var screen = await OpenAsync(api, locale: locale);

        Assert.Equal((label, expected), (screen.KindLabel, screen.Products[0].Kind));
    }

    [Theory]
    [InlineData("en", "The copies were made and their cards opened.")]
    [InlineData("it", "Le copie sono state create e i loro cartellini aperti.")]
    public async Task PrintedDatapadsAreNotSaidToHaveTwoSides(string locale, string expected)
    {
        var api = new FakeWorkbenchProductApi();
        api.Add("Tablet", cardKind: "datapad");
        var screen = await OpenAsync(api, locale: locale);
        SelectFirst(screen, 1);

        await screen.PrintCommand.ExecuteAsync();

        Assert.Equal(expected, screen.StatusMessage);
    }

    [Fact]
    public async Task ReprintedDatapadIsNotSaidToHaveTwoSides()
    {
        var api = new FakeWorkbenchProductApi();
        api.Add("Tablet", state: "printed", cardKind: "datapad");
        var screen = await OpenAsync(api);
        screen.ShowAll = true;
        SelectFirst(screen, 1);

        await screen.ReprintCommand.ExecuteAsync();

        Assert.Null(screen.StatusMessage);
    }

    [Theory]
    [InlineData("en")]
    [InlineData("it")]
    public async Task PrintedDatapadCanBeCancelled(string locale)
    {
        var api = new FakeWorkbenchProductApi();
        api.Add("Tablet", state: "printed", cardKind: "datapad");
        var screen = await OpenAsync(api, locale: locale);
        await FindAsync(screen, "ABC234");
        SelectFirst(screen, 1);

        await screen.CancelProductCommand.ExecuteAsync();

        Assert.Equal("cancelled", api.Products[0].State);
    }

    [Theory]
    [InlineData("substance", "item")]
    [InlineData("item", "datapad")]
    [InlineData("substance", "datapad")]
    public async Task DifferentCardsDoNotPrintTogether(string first, string second)
    {
        var api = new FakeWorkbenchProductApi();
        api.Add("First", cardKind: first);
        api.Add("Second", cardKind: second);
        var screen = await OpenAsync(api);

        SelectFirst(screen, 2);

        Assert.False(screen.PrintCommand.CanExecute(null));
    }

    [Fact]
    public async Task ReprintSendsTheCopiesOfTheSelectedProducts()
    {
        var api = new FakeWorkbenchProductApi();
        var printed = api.Add("Calm drops", state: "printed");
        var handedOver = api.Add("Sleeping gas", state: "handedOver");
        var screen = await OpenAsync(api);
        screen.ShowAll = true;
        SelectFirst(screen, 2);

        await screen.ReprintCommand.ExecuteAsync();

        Assert.Equal(
            [handedOver.CopyId!.Value, printed.CopyId!.Value],
            api.Sent("reprint-product-card").Single().GetProperty("copyIds").EnumerateArray().Select(id => id.GetGuid()));
    }

    [Fact]
    public async Task WaitingProductCannotBeHandedOver()
    {
        var screen = await OpenAsync(ApiWithThreeWaiting());

        SelectFirst(screen, 1);

        Assert.False(screen.HandOverCommand.CanExecute(null));
    }

    [Fact]
    public async Task HandOverSendsTheTypedPickupCode()
    {
        var api = new FakeWorkbenchProductApi();
        var screen = await OpenPrintedAsync(api, HandingOver(" ABC234 "));

        await screen.HandOverCommand.ExecuteAsync();

        Assert.Equal("ABC234", api.Sent("hand-over-product").Single().GetProperty("pickupCode").GetString());
    }

    [Theory]
    [InlineData("en", "This pickup code does not match.")]
    [InlineData("it", "Questo codice di ritiro non corrisponde.")]
    public async Task WrongPickupCodeIsExplainedInTheDialog(string locale, string expected)
    {
        var api = new FakeWorkbenchProductApi();
        api.Failures["hand-over-product"] = new ManagementApiException("errors.wrongPickupCode", HttpStatusCode.Conflict);
        var dialogs = HandingOver("XYZ789");
        var screen = await OpenPrintedAsync(api, dialogs, locale);

        await screen.HandOverCommand.ExecuteAsync();

        Assert.Equal((expected, false), (dialogs.LastHandOver!.ErrorMessage, dialogs.LastHandOver.IsSaved));
    }

    [Fact]
    public async Task EmptyPickupCodeSendsNothing()
    {
        var api = new FakeWorkbenchProductApi();
        var screen = await OpenPrintedAsync(api, HandingOver(" "));

        await screen.HandOverCommand.ExecuteAsync();

        Assert.Empty(api.Submissions);
    }

    [Theory]
    [InlineData("en", "Cancel this product? Its pickup code and its printed card will stop working. This cannot be undone.")]
    [InlineData("it", "Annullare questo prodotto? Il codice di ritiro e il cartellino stampato non funzioneranno più. L'operazione non può essere annullata.")]
    public async Task CancellingAsksFirst(string locale, string expected)
    {
        var dialogs = new FakeWorkbenchProductDialogs { ConfirmResult = false };
        var api = ApiWithThreeWaiting();
        var screen = await OpenAsync(api, dialogs, locale);
        SelectFirst(screen, 1);

        await screen.CancelProductCommand.ExecuteAsync();

        Assert.Equal((expected, 0), (dialogs.LastConfirmation?.Message, api.Submissions.Count));
    }

    [Theory]
    [InlineData("en", "Cancel this product? Its pickup code and its printed card will stop working, and its datapad will be archived with a new access code. This cannot be undone.")]
    [InlineData("it", "Annullare questo prodotto? Il codice di ritiro e il cartellino stampato non funzioneranno più, e il suo datapad verrà archiviato con un nuovo codice di accesso. L'operazione non può essere annullata.")]
    public async Task CancellingAPrintedDatapadWarnsThatItIsArchived(string locale, string expected) =>
        Assert.Equal(expected, await CancelWarningForDatapadAsync("printed", locale));

    [Fact]
    public async Task CancellingAWaitingDatapadDoesNotSpeakOfAnArchivedOne() =>
        Assert.Equal("Cancel this product? Its pickup code and its printed card will stop working. This cannot be undone.",
            await CancelWarningForDatapadAsync("waiting", "en"));

    [Theory]
    [InlineData("waiting", false)]
    [InlineData("printed", true)]
    public async Task CancellationSaysWhichStateTheUserSaw(string state, bool expected)
    {
        var api = new FakeWorkbenchProductApi();
        api.Add("Calm drops", state: state);
        var screen = await OpenAsync(api);
        await FindAsync(screen, "ABC234");
        SelectFirst(screen, 1);

        await screen.CancelProductCommand.ExecuteAsync();

        Assert.Equal(expected, api.Sent("cancel-product").Single().GetProperty("sawPrinted").GetBoolean());
    }

    [Theory]
    [InlineData("en", "Action completed. The list could not be loaded again. Choose Reload.")]
    [InlineData("it", "Azione completata. Non è stato possibile caricare di nuovo l'elenco. Scegli Ricarica.")]
    public async Task HandOverIsReportedEvenWhenTheReloadFails(string locale, string expected)
    {
        var api = new FakeWorkbenchProductApi();
        var screen = await OpenPrintedAsync(api, HandingOver("ABC234"), locale);
        api.LoadFailure = new HttpRequestException("offline");

        await screen.HandOverCommand.ExecuteAsync();

        Assert.Equal(expected, screen.StatusMessage);
    }

    [Fact]
    public async Task CancellationIsReportedEvenWhenTheReloadFails()
    {
        var api = new FakeWorkbenchProductApi();
        var screen = await OpenPrintedAsync(api, new FakeWorkbenchProductDialogs());
        api.LoadFailure = new HttpRequestException("offline");

        await screen.CancelProductCommand.ExecuteAsync();

        Assert.Equal("Action completed. The list could not be loaded again. Choose Reload.", screen.StatusMessage);
    }

    [Fact]
    public async Task RepeatAfterALostRequestUsesTheSameRequestId()
    {
        var api = new FakeWorkbenchProductApi();
        api.Failures["hand-over-product"] = new HttpRequestException("The request was lost.");
        var screen = await OpenPrintedAsync(api, HandingOver("ABC234"));
        await screen.HandOverCommand.ExecuteAsync();

        await screen.HandOverCommand.ExecuteAsync();

        var requestIds = api.Sent("hand-over-product").Select(RequestId).ToArray();
        Assert.Equal((2, 1), (requestIds.Length, requestIds.Distinct().Count()));
    }

    [Fact]
    public async Task AnotherActionAfterALostRequestClosesTheOldOneFirst()
    {
        var api = new FakeWorkbenchProductApi();
        api.Failures["hand-over-product"] = new HttpRequestException("The request was lost.");
        var screen = await OpenPrintedAsync(api, HandingOver("ABC234"));
        await screen.HandOverCommand.ExecuteAsync();

        await screen.CancelProductCommand.ExecuteAsync();

        Assert.Equal(["hand-over-product", "close-request", "cancel-product"], api.Submissions.Select(submission => submission.ActionName));
    }

    [Fact]
    public async Task AnotherActionStopsWhenTheOldRequestHadGoneThrough()
    {
        var api = new FakeWorkbenchProductApi();
        api.LostAnswers.Add("hand-over-product");
        var screen = await OpenPrintedAsync(api, HandingOver("ABC234"));
        await screen.HandOverCommand.ExecuteAsync();

        await screen.CancelProductCommand.ExecuteAsync();

        Assert.Equal(
            ("handedOver", "An earlier request for this product had already gone through, so nothing else was done. Check the list."),
            (api.Products[0].State, screen.StatusMessage));
    }

    [Fact]
    public async Task RepeatOfARequestThatWasClosedSaysToTryAgain()
    {
        var api = new FakeWorkbenchProductApi();
        api.Failures["hand-over-product"] = new HttpRequestException("The request was lost.");
        api.LostAnswers.Add("close-request");
        var dialogs = HandingOver("ABC234");
        var screen = await OpenPrintedAsync(api, dialogs);
        await screen.HandOverCommand.ExecuteAsync();
        await screen.CancelProductCommand.ExecuteAsync();

        await screen.HandOverCommand.ExecuteAsync();

        Assert.Equal("This change was not saved. Try again.", dialogs.LastHandOver!.ErrorMessage);
    }

    [Fact]
    public async Task RefusedRequestIsNotRepeatedUnderItsOldId()
    {
        var api = new FakeWorkbenchProductApi();
        api.Failures["hand-over-product"] = new ManagementApiException("errors.wrongPickupCode", HttpStatusCode.Conflict);
        var screen = await OpenPrintedAsync(api, HandingOver("ABC234"));
        await screen.HandOverCommand.ExecuteAsync();

        await screen.HandOverCommand.ExecuteAsync();

        Assert.Equal(2, api.Sent("hand-over-product").Select(RequestId).Distinct().Count());
    }

    [Fact]
    public async Task ReaderGetsNoActions()
    {
        var api = new FakeWorkbenchProductApi { CanWrite = false };
        api.Add("Calm drops");
        var screen = await OpenAsync(api);

        SelectFirst(screen, 1);

        Assert.Equal((false, false, false),
            (screen.CanWrite, screen.PrintCommand.CanExecute(null), screen.CancelProductCommand.CanExecute(null)));
    }

    [Theory]
    [InlineData("en", "Workbench products")]
    [InlineData("it", "Prodotti dei banchi di lavoro")]
    public async Task HeadingIsLocalized(string locale, string expected)
    {
        var screen = await OpenAsync(new FakeWorkbenchProductApi(), locale: locale);

        Assert.Equal(expected, screen.Heading);
    }

    [Fact]
    public async Task SwitchingLanguageKeepsTheSelection()
    {
        var screen = await OpenAsync(ApiWithThreeWaiting());
        SelectFirst(screen, 1);

        screen.Locale = "it";

        Assert.Equal(["In attesa"], screen.SelectedProducts.Select(product => product.State));
    }

    internal static FakeWorkbenchProductApi ApiWithThreeWaiting()
    {
        var api = new FakeWorkbenchProductApi();
        api.Add("Product 1", "AAA222");
        api.Add("Product 2", "BBB333");
        api.Add("Product 3", "CCC444");
        return api;
    }

    internal static async Task<WorkbenchProductScreenViewModel> OpenAsync(
        FakeWorkbenchProductApi api, FakeWorkbenchProductDialogs? dialogs = null, string locale = "en")
    {
        var screen = new WorkbenchProductScreenViewModel(api, new JsonLocalizer(), dialogs ?? new FakeWorkbenchProductDialogs(),
            "http://localhost/api", locale, FakeWorkbenchProductApi.ProductsHref);
        await screen.LoadAsync();
        return screen;
    }

    internal static void SelectFirst(WorkbenchProductScreenViewModel screen, int count)
    {
        foreach (var product in screen.Products.Take(count))
        {
            screen.SelectedProducts.Add(product);
        }
    }

    internal static IEnumerable<string> Names(WorkbenchProductScreenViewModel screen) =>
        screen.Products.Select(product => product.ProductName);

    /// <summary>Opens the screen with one printed product, found by its code and selected.</summary>
    private static async Task<WorkbenchProductScreenViewModel> OpenPrintedAsync(
        FakeWorkbenchProductApi api, FakeWorkbenchProductDialogs dialogs, string locale = "en")
    {
        api.Add("Calm drops", state: "printed");
        var screen = await OpenAsync(api, dialogs, locale);
        await FindAsync(screen, "ABC234");
        SelectFirst(screen, 1);
        return screen;
    }

    /// <summary>What the user is asked when cancelling a datapad product in this state.</summary>
    private static async Task<string?> CancelWarningForDatapadAsync(string state, string locale)
    {
        var dialogs = new FakeWorkbenchProductDialogs { ConfirmResult = false };
        var api = new FakeWorkbenchProductApi();
        api.Add("Tablet", state: state, cardKind: "datapad");
        var screen = await OpenAsync(api, dialogs, locale);
        await FindAsync(screen, "ABC234");
        SelectFirst(screen, 1);

        await screen.CancelProductCommand.ExecuteAsync();

        return dialogs.LastConfirmation?.Message;
    }

    private static FakeWorkbenchProductDialogs HandingOver(string pickupCode) => new()
    {
        OnHandOver = handOver =>
        {
            handOver.PickupCodeText = pickupCode;
            return handOver.SaveCommand.ExecuteAsync();
        }
    };

    private static Task FindAsync(WorkbenchProductScreenViewModel screen, string code)
    {
        screen.PickupCodeText = code;
        return screen.FindByCodeCommand.ExecuteAsync();
    }

    private static Guid RequestId(JsonElement body) => body.GetProperty("requestId").GetGuid();
}
