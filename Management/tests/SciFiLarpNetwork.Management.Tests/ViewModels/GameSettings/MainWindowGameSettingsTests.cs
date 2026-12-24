using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;
using SciFiLarpNetwork.Management.Tests.ViewModels.Players;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;
using SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.GameSettings;

public sealed class MainWindowGameSettingsTests
{
    [Fact]
    public async Task ConnectRecognizesTheGameSettingsLink()
    {
        var viewModel = CreateViewModel(new FakeGameSettingsApi());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal(
            [new NavigationItem("Game settings", FakeGameSettingsApi.SettingsHref, NavigationScreen.GameSettings)],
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

    private static MainWindowViewModel CreateViewModel(FakeGameSettingsApi api) =>
        new(api, new NullSettingsStore(), new JsonLocalizer(), new FakeCatalogDialogs(), new FakeNetworkDialogs(), new FakePlayerDialogs(),
            new FakeCardTemplateDialogs(), new FakeLarpEventDialogs(), new FakeMessageDialogs(), new FakeNewsDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Items.FakeItemDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Substances.FakeSubstanceDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Datapads.FakeDatapadDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeConditionDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeEventPrintDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeAdministratorAccountDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeDeviceDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeGameSettingsDialogs(), new ManagementSettings());
}
