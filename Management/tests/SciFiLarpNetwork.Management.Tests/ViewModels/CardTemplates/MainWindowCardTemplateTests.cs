using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;
using SciFiLarpNetwork.Management.Tests.ViewModels.Players;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;

public sealed class MainWindowCardTemplateTests
{
    [Fact]
    public async Task ConnectRecognizesTheCardTemplatesLink()
    {
        var viewModel = CreateViewModel(new FakeCardTemplateApi());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal(
            [new NavigationItem("Card templates", FakeCardTemplateApi.TemplatesHref, NavigationScreen.CardTemplates)],
            viewModel.NavigationItems);
    }

    [Fact]
    public async Task SelectingTheCardTemplatesLinkShowsTheScreen()
    {
        var viewModel = CreateViewModel(new FakeCardTemplateApi());
        await viewModel.ConnectCommand.ExecuteAsync();

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.Equal(
            new { IsOpen = true, IsSummaryVisible = false, State = (string?)"Default" },
            new
            {
                IsOpen = viewModel.IsCardTemplatesOpen,
                IsSummaryVisible = viewModel.IsResourceSummaryVisible,
                State = viewModel.CardTemplates?.Templates[0].State
            });
    }

    private static MainWindowViewModel CreateViewModel(FakeCardTemplateApi api) =>
        new(api, new NullSettingsStore(), new JsonLocalizer(), new FakeCatalogDialogs(), new FakeNetworkDialogs(), new FakePlayerDialogs(),
            new FakeCardTemplateDialogs(), new FakeLarpEventDialogs(), new FakeMessageDialogs(), new FakeNewsDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Items.FakeItemDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Substances.FakeSubstanceDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Datapads.FakeDatapadDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeConditionDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeEventPrintDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeAdministratorAccountDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeDeviceDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeGameSettingsDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeWorkbenchProductDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeHackingPlugDialogs(), new ManagementSettings());
}
