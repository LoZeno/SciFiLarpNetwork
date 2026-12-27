using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.HackingPlugs;

public sealed class HackingPlugCardPrintTests
{
    private const string PrintAction = "print-hacking-plug-cards";
    private readonly FakeHackingPlugApi _api = new();
    private readonly FakeHackingPlugDialogs _dialogs = new() { OnCardPrint = editor => editor.SaveCommand.ExecuteAsync() };

    public static TheoryData<Exception> LostAnswers => [new HttpRequestException(), new TaskCanceledException()];

    [Fact]
    public async Task OnlyTheSelectedPlugIsTicked()
    {
        var screen = await OpenAsync();
        screen.SelectedPlug = screen.Plugs[1];

        await screen.PrintCardsCommand.ExecuteAsync();

        Assert.Equal([("Needle", false), ("Spike", true)],
            _dialogs.LastCardPrint!.Choices.Select(choice => (choice.DisplayName, choice.IsSelected)));
    }

    [Fact]
    public async Task OnlyTheTickedPlugsArePrinted()
    {
        var screen = await OpenAsync();
        screen.SelectedPlug = screen.Plugs[1];

        await screen.PrintCardsCommand.ExecuteAsync();

        Assert.Equal([_api.Plugs[1].Id], PlugIds(PrintAction));
    }

    [Fact]
    public async Task PrintedCardsAreSavedAndReported()
    {
        var screen = await OpenSelectedAsync();

        await screen.PrintCardsCommand.ExecuteAsync();

        Assert.Equal((("plug-cards.pdf", FakeHackingPlugApi.CardsPdf), "Plug cards saved."), (_dialogs.LastSaved, screen.StatusMessage));
    }

    [Fact]
    public async Task DialogWarnsThatOldCardsStopWorking()
    {
        var screen = await OpenSelectedAsync();

        await screen.PrintCardsCommand.ExecuteAsync();

        Assert.Equal("New codes are made for these plugs. The cards already printed for them stop working.",
            _dialogs.LastCardPrint!.Warning);
    }

    [Fact]
    public async Task NothingTickedPrintsNothing()
    {
        var screen = await OpenAsync();

        await screen.PrintCardsCommand.ExecuteAsync();

        Assert.Equal((0, "Select at least one plug."), (_api.Submissions.Count, _dialogs.LastCardPrint!.ErrorMessage));
    }

    [Fact]
    public async Task CancelledFilePickerPrintsNothingAndKeepsTheDialogOpen()
    {
        _dialogs.PicksFile = false;
        var screen = await OpenSelectedAsync();

        await screen.PrintCardsCommand.ExecuteAsync();

        Assert.Equal((0, false), (_api.Submissions.Count, _dialogs.LastCardPrint!.IsSaved));
    }

    [Fact]
    public async Task LockedFilePrintsNothingAndSaysThatNoCodeChanged()
    {
        _dialogs.SaveFailureBeforePrint = new IOException("The file is open in another program.");
        var screen = await OpenSelectedAsync();

        await screen.PrintCardsCommand.ExecuteAsync();

        Assert.Equal((0, Text("hackingPlugs.cardsFileLocked")), (_api.Submissions.Count, _dialogs.LastCardPrint!.ErrorMessage));
    }

    [Fact]
    public async Task UnwritableFileAfterThePrintSaysToPrintAgain()
    {
        _dialogs.SaveFailureAfterPrint = new UnauthorizedAccessException("The folder is read-only.");
        var screen = await OpenSelectedAsync();

        await screen.PrintCardsCommand.ExecuteAsync();

        Assert.Equal(Text("hackingPlugs.cardsNotWritten"), _dialogs.LastCardPrint!.ErrorMessage);
    }

    [Theory]
    [MemberData(nameof(LostAnswers))]
    public async Task LostAnswerSaysThatTheOldCardsMayNoLongerWork(Exception lost)
    {
        _api.SubmitFailures[PrintAction] = lost;
        var screen = await OpenSelectedAsync();

        await screen.PrintCardsCommand.ExecuteAsync();

        Assert.Equal(Text("hackingPlugs.cardsMayHaveChanged"), _dialogs.LastCardPrint!.ErrorMessage);
    }

    [Fact]
    public async Task RefusedPrintShowsTheReason()
    {
        _api.SubmitFailures[PrintAction] = new ManagementApiException("errors.tooManyPlugs", HttpStatusCode.BadRequest);
        var screen = await OpenSelectedAsync();

        await screen.PrintCardsCommand.ExecuteAsync();

        Assert.Equal("Too many cards at once. Print at most 200.", _dialogs.LastCardPrint!.ErrorMessage);
    }

    [Fact]
    public async Task ReadersPreviewTheCardsOfTheListedPlugs()
    {
        var api = new FakeHackingPlugApi { CanWrite = false };
        api.Add("Spike");
        var screen = await OpenAsync(api);

        await screen.PreviewCardsCommand.ExecuteAsync();

        Assert.Equal(("plug-cards-preview.pdf", FakeHackingPlugApi.CardsPdf), _dialogs.LastPreviewed);
    }

    [Fact]
    public async Task PreviewSendsEveryListedPlug()
    {
        var screen = await OpenAsync();

        await screen.PreviewCardsCommand.ExecuteAsync();

        Assert.Equal(_api.Plugs.Select(plug => plug.Id), PlugIds("preview-hacking-plug-cards"));
    }

    [Fact]
    public async Task PreviewWithoutAViewerSaysSo()
    {
        _dialogs.PreviewResult = false;
        var screen = await OpenAsync();

        await screen.PreviewCardsCommand.ExecuteAsync();

        Assert.Equal("No program could open the PDF.", screen.StatusMessage);
    }

    [Fact]
    public async Task EmptyListHasNoCards()
    {
        var screen = await OpenAsync(new FakeHackingPlugApi());

        Assert.Equal((false, false), (screen.PreviewCardsCommand.CanExecute(null), screen.PrintCardsCommand.CanExecute(null)));
    }

    private static string Text(string key) => new JsonLocalizer().Translate(key, "en");

    private Guid[] PlugIds(string action) =>
        _api.Sent(action).GetProperty("plugIds").Deserialize<Guid[]>()!;

    private async Task<HackingPlugScreenViewModel> OpenAsync(FakeHackingPlugApi? api = null)
    {
        if (api is null)
        {
            _api.Add("Needle");
            _api.Add("Spike");
        }

        var screen = new HackingPlugScreenViewModel(api ?? _api, new JsonLocalizer(), _dialogs, "http://localhost/api", "en",
            FakeHackingPlugApi.PlugsHref);
        await screen.LoadAsync();
        return screen;
    }

    private async Task<HackingPlugScreenViewModel> OpenSelectedAsync()
    {
        var screen = await OpenAsync();
        screen.SelectedPlug = screen.Plugs[0];
        return screen;
    }
}
