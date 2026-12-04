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

    private static MainWindowViewModel CreateViewModel(FakeEventPrintApi api) =>
        new(api, new NullSettingsStore(), new JsonLocalizer(), new FakeCatalogDialogs(), new FakeNetworkDialogs(), new FakePlayerDialogs(),
            new FakeCardTemplateDialogs(), new FakeLarpEventDialogs(), new FakeMessageDialogs(), new FakeNewsDialogs(), new FakeItemDialogs(),
            new FakeSubstanceDialogs(), new FakeDatapadDialogs(), new FakeConditionDialogs(), new FakeEventPrintDialogs(), new ManagementSettings());
}
