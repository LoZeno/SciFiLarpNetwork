using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;
using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using SciFiLarpNetwork.Management.Tests.ViewModels.Players;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.AdministratorAccounts;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.AdministratorAccounts;

public sealed class MainWindowAdministratorAccountTests
{
    [Fact]
    public async Task ConnectRecognizesTheAdministratorAccountsLink()
    {
        var viewModel = CreateViewModel(new FakeAdministratorAccountApi());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal(
            [new NavigationItem("Administrator accounts", FakeAdministratorAccountApi.AccountsHref, NavigationScreen.AdministratorAccounts)],
            viewModel.NavigationItems);
    }

    [Fact]
    public async Task SelectingTheAdministratorAccountsLinkShowsTheAccountsScreen()
    {
        var api = new FakeAdministratorAccountApi();
        api.AddAccount("operator", AdministratorRoles.Administrator);
        var viewModel = CreateViewModel(api);
        await viewModel.ConnectCommand.ExecuteAsync();

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.Equal(
            new { IsOpen = true, IsSummaryVisible = false, Accounts = "operator" },
            new
            {
                IsOpen = viewModel.IsAdministratorAccountsOpen,
                IsSummaryVisible = viewModel.IsResourceSummaryVisible,
                Accounts = string.Join(',', viewModel.AdministratorAccounts!.Accounts.Select(account => account.UserName))
            });
    }

    private static MainWindowViewModel CreateViewModel(FakeAdministratorAccountApi api) =>
        new(api, new NullSettingsStore(), new JsonLocalizer(), new FakeCatalogDialogs(), new FakeNetworkDialogs(), new FakePlayerDialogs(),
            new FakeCardTemplateDialogs(), new FakeLarpEventDialogs(), new FakeMessageDialogs(), new FakeNewsDialogs(),
            new SciFiLarpNetwork.Management.Tests.ViewModels.Items.FakeItemDialogs(),
            new SciFiLarpNetwork.Management.Tests.ViewModels.Substances.FakeSubstanceDialogs(),
            new SciFiLarpNetwork.Management.Tests.ViewModels.Datapads.FakeDatapadDialogs(), new FakeConditionDialogs(),
            new FakeEventPrintDialogs(), new FakeAdministratorAccountDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeDeviceDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeGameSettingsDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeWorkbenchProductDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeHackingPlugDialogs(), new ManagementSettings());
}
