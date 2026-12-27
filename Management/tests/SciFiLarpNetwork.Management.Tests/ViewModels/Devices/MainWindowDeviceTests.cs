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

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Devices;

public sealed class MainWindowDeviceTests
{
    [Fact]
    public async Task ConnectRecognizesTheRegisteredDevicesLink()
    {
        var viewModel = CreateViewModel(FakeDeviceApi.WithNetworks());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal(
            [new NavigationItem("Registered devices", FakeDeviceApi.DevicesHref, NavigationScreen.Devices)],
            viewModel.NavigationItems);
    }

    [Fact]
    public async Task SelectingTheRegisteredDevicesLinkShowsTheDevicesScreen()
    {
        var api = FakeDeviceApi.WithNetworks();
        api.AddDevice("Lab terminal", api.Networks[0]);
        var viewModel = CreateViewModel(api);
        await viewModel.ConnectCommand.ExecuteAsync();

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.Equal(
            new { IsOpen = true, IsSummaryVisible = false, Devices = "Lab terminal" },
            new
            {
                IsOpen = viewModel.IsDevicesOpen,
                IsSummaryVisible = viewModel.IsResourceSummaryVisible,
                Devices = string.Join(',', viewModel.Devices!.Devices.Select(device => device.Name))
            });
    }

    private static MainWindowViewModel CreateViewModel(FakeDeviceApi api) =>
        new(api, new NullSettingsStore(), new JsonLocalizer(), new FakeCatalogDialogs(), new FakeNetworkDialogs(), new FakePlayerDialogs(),
            new FakeCardTemplateDialogs(), new FakeLarpEventDialogs(), new FakeMessageDialogs(), new FakeNewsDialogs(),
            new SciFiLarpNetwork.Management.Tests.ViewModels.Items.FakeItemDialogs(),
            new SciFiLarpNetwork.Management.Tests.ViewModels.Substances.FakeSubstanceDialogs(),
            new SciFiLarpNetwork.Management.Tests.ViewModels.Datapads.FakeDatapadDialogs(), new FakeConditionDialogs(),
            new FakeEventPrintDialogs(), new FakeAdministratorAccountDialogs(), new FakeDeviceDialogs(), new FakeGameSettingsDialogs(), new FakeWorkbenchProductDialogs(), new FakeHackingPlugDialogs(), new ManagementSettings());
}
