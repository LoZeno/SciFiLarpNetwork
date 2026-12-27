using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;
using SciFiLarpNetwork.Management.Tests.ViewModels.Datapads;
using SciFiLarpNetwork.Management.Tests.ViewModels.Items;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;
using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using SciFiLarpNetwork.Management.Tests.ViewModels.Players;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.Tests.ViewModels.Substances;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.GameSettings;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.GameSettings;

public sealed class MainWindowGameSettingsTests
{
    [Fact]
    public async Task ConnectRecognizesTheGameSettingsLink()
    {
        var viewModel = CreateViewModel(new FakeGameSettingsApi());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Contains(
            new NavigationItem("Game settings", FakeGameSettingsApi.SettingsHref, NavigationScreen.GameSettings),
            viewModel.NavigationItems);
    }

    [Fact]
    public async Task SelectingTheGameSettingsLinkShowsTheScreen()
    {
        var viewModel = CreateViewModel(new FakeGameSettingsApi());
        await viewModel.ConnectCommand.ExecuteAsync();

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.Equal(
            new { IsOpen = true, IsSummaryVisible = false, Section = (string?)"Wait times" },
            new
            {
                IsOpen = viewModel.IsGameSettingsOpen,
                IsSummaryVisible = viewModel.IsResourceSummaryVisible,
                Section = viewModel.GameSettings?.Sections[0].Title
            });
    }

    [Fact]
    public async Task UnsavedEditSurvivesAVisitToAnotherScreen()
    {
        var viewModel = await OpenedAsync(new FakeGameSettingsApi());
        FirstWait(viewModel).Text = "10";

        VisitAnotherScreen(viewModel);

        Assert.Equal("10", FirstWait(viewModel).Text);
    }

    [Fact]
    public async Task ReturningShowsWhatAnotherAdministratorSaved()
    {
        var api = new FakeGameSettingsApi();
        var viewModel = await OpenedAsync(api);
        api.WaitTimes.ChangeElsewhere("medicalAnalysisSeconds", 99);

        VisitAnotherScreen(viewModel);

        Assert.Equal("99", FirstWait(viewModel).Text);
    }

    [Fact]
    public async Task EditKeptOverAVisitNeverOverwritesAnotherChange()
    {
        var api = new FakeGameSettingsApi();
        var viewModel = await OpenedAsync(api);
        FirstWait(viewModel).Text = "10";
        api.WaitTimes.ChangeElsewhere("medicalAnalysisSeconds", 99);
        VisitAnotherScreen(viewModel);

        await viewModel.GameSettings!.Sections[0].SaveCommand.ExecuteAsync();

        Assert.Equal(99, api.WaitTimes.Values["medicalAnalysisSeconds"]!.GetValue<int>());
    }

    [Fact]
    public async Task DiscardingAnEditKeptOverAVisitShowsWhatAnotherAdministratorSaved()
    {
        var api = new FakeGameSettingsApi();
        var viewModel = await OpenedAsync(api);
        FirstWait(viewModel).Text = "10";
        api.WaitTimes.ChangeElsewhere("medicalAnalysisSeconds", 99);
        VisitAnotherScreen(viewModel);

        await viewModel.GameSettings!.Sections[0].DiscardCommand.ExecuteAsync();

        Assert.Equal("99", FirstWait(viewModel).Text);
    }

    [Fact]
    public async Task TypingTheOldValueBackStillOffersDiscardAfterAnotherChange()
    {
        var api = new FakeGameSettingsApi();
        var viewModel = await OpenedAsync(api);
        FirstWait(viewModel).Text = "10";
        api.WaitTimes.ChangeElsewhere("medicalAnalysisSeconds", 99);
        VisitAnotherScreen(viewModel);

        FirstWait(viewModel).Text = "30";

        Assert.True(viewModel.GameSettings!.Sections[0].DiscardCommand.CanExecute(null));
    }

    [Fact]
    public async Task RestoreDefaultsIsOfferedWhenAnotherAdministratorChangedTheDefaults()
    {
        var api = new FakeGameSettingsApi();
        var viewModel = await OpenedAsync(api);
        FirstWait(viewModel).Text = "10";
        api.WaitTimes.ChangeElsewhere("medicalAnalysisSeconds", 99);

        VisitAnotherScreen(viewModel);

        Assert.True(viewModel.GameSettings!.Sections[0].RestoreDefaultsCommand.CanExecute(null));
    }

    [Fact]
    public async Task FailedReloadOnReturnClearsTheSelection()
    {
        var api = new FakeGameSettingsApi();
        var viewModel = await OpenedAsync(api);
        api.NextLoadFailure = new HttpRequestException("Lost");

        VisitAnotherScreen(viewModel);

        Assert.Null(viewModel.SelectedNavigationItem);
    }

    [Fact]
    public async Task SelectingAgainAfterAFailedReloadShowsWhatWasSaved()
    {
        var api = new FakeGameSettingsApi();
        var viewModel = await OpenedAsync(api);
        api.WaitTimes.ChangeElsewhere("medicalAnalysisSeconds", 99);
        api.NextLoadFailure = new HttpRequestException("Lost");
        VisitAnotherScreen(viewModel);

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.Equal("99", FirstWait(viewModel).Text);
    }

    [Fact]
    public async Task SelectingAgainAfterAFailedReloadKeepsAnUnsavedEdit()
    {
        var api = new FakeGameSettingsApi();
        var viewModel = await OpenedAsync(api);
        FirstWait(viewModel).Text = "10";
        api.NextLoadFailure = new HttpRequestException("Lost");
        VisitAnotherScreen(viewModel);

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.Equal("10", FirstWait(viewModel).Text);
    }

    [Fact]
    public async Task ConnectingAgainDropsUnsavedEdits()
    {
        var viewModel = await OpenedAsync(new FakeGameSettingsApi());
        FirstWait(viewModel).Text = "10";

        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.Equal("30", FirstWait(viewModel).Text);
    }

    private static void VisitAnotherScreen(MainWindowViewModel viewModel)
    {
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[1];
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
    }

    private static NumberRowViewModel FirstWait(MainWindowViewModel viewModel) =>
        (NumberRowViewModel)viewModel.GameSettings!.Sections[0].Rows[0];

    private static async Task<MainWindowViewModel> OpenedAsync(FakeGameSettingsApi api)
    {
        var viewModel = CreateViewModel(api);
        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        return viewModel;
    }

    private static MainWindowViewModel CreateViewModel(FakeGameSettingsApi api) =>
        new(api, new NullSettingsStore(), new JsonLocalizer(), new FakeCatalogDialogs(),
            new FakeNetworkDialogs(), new FakePlayerDialogs(), new FakeCardTemplateDialogs(), new FakeLarpEventDialogs(),
            new FakeMessageDialogs(), new FakeNewsDialogs(), new FakeItemDialogs(), new FakeSubstanceDialogs(), new FakeDatapadDialogs(),
            new FakeConditionDialogs(), new FakeEventPrintDialogs(), new FakeAdministratorAccountDialogs(), new FakeDeviceDialogs(),
            new FakeGameSettingsDialogs(), new FakeWorkbenchProductDialogs(), new FakeHackingPlugDialogs(), new ManagementSettings());
}
