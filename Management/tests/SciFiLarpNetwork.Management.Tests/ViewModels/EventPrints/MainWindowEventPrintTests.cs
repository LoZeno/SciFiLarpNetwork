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
using SciFiLarpNetwork.Management.ViewModels.EventPrints;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.EventPrints;

public sealed class MainWindowEventPrintTests
{
    [Fact]
    public async Task ConnectTellsTheEventPrintingLinkFromTheEventsLink()
    {
        var viewModel = CreateViewModel(new FakeEventPrintApi());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal(
            [
                new NavigationItem("Events", FakeEventPrintApi.EventsHref, NavigationScreen.Events),
                new NavigationItem("Event printing", FakeEventPrintApi.EventsHref, NavigationScreen.EventPrints)
            ],
            viewModel.NavigationItems);
    }

    [Fact]
    public async Task SelectingTheEventPrintingLinkShowsTheScreen()
    {
        var api = new FakeEventPrintApi();
        api.AddEvent("Fort weekend");
        var viewModel = CreateViewModel(api);
        await viewModel.ConnectCommand.ExecuteAsync();

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[1];

        Assert.Equal(
            new { IsOpen = true, IsEventsOpen = false, Count = (int?)1 },
            new { IsOpen = viewModel.IsEventPrintsOpen, viewModel.IsEventsOpen, Count = viewModel.EventPrints?.Events.Count });
    }

    [Fact]
    public async Task EventPrintingKeepsItsPageResultsAndRetryAfterAVisitToAnotherScreen()
    {
        var api = new FakeEventPrintApi { PageSize = 1 };
        api.AddEvent("Moon base");
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        api.PrintFailures["items"] = new Queue<Exception>([new HttpRequestException("Lost")]);
        var viewModel = CreateViewModel(api);
        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[1];
        await viewModel.EventPrints!.NextCommand.ExecuteAsync();
        await EventPrintScreenViewModelTests.SelectEventAsync(viewModel.EventPrints!, 0);
        await viewModel.EventPrints!.PrintCommand.ExecuteAsync();

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[1];

        Assert.Equal(
            ["Items: failed. The network service is unavailable", "Ingredients: nothing to print", "Substances: nothing to print",
                "Datapads: nothing to print", "Retry: True"],
            [.. viewModel.EventPrints!.PrintResults, $"Retry: {viewModel.EventPrints.CanRetry}"]);
    }

    [Fact]
    public async Task ConnectingAgainStartsEventPrintingAfresh()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        api.PrintFailures["items"] = new Queue<Exception>([new HttpRequestException("Lost")]);
        var viewModel = CreateViewModel(api);
        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[1];
        await EventPrintScreenViewModelTests.SelectEventAsync(viewModel.EventPrints!, 0);
        await viewModel.EventPrints!.PrintCommand.ExecuteAsync();

        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[1];

        Assert.Equal((false, (EventPrintEventListItem?)null), (viewModel.EventPrints!.HasPrintResults, viewModel.EventPrints.SelectedEvent));
    }

    private static MainWindowViewModel CreateViewModel(FakeEventPrintApi api) =>
        new(api, new NullSettingsStore(), new JsonLocalizer(), new FakeCatalogDialogs(), new FakeNetworkDialogs(), new FakePlayerDialogs(),
            new FakeCardTemplateDialogs(), new FakeLarpEventDialogs(), new FakeMessageDialogs(), new FakeNewsDialogs(), new FakeItemDialogs(),
            new FakeSubstanceDialogs(), new FakeDatapadDialogs(), new FakeConditionDialogs(), new FakeEventPrintDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeAdministratorAccountDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeDeviceDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeGameSettingsDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeWorkbenchProductDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeHackingPlugDialogs(), new ManagementSettings());
}
