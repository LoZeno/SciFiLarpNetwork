using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;
using System.Net;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Players;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.ViewModels;

using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Skills;

public sealed class MainWindowTalentCatalogTests
{
    [Fact]
    public async Task ConnectRecognizesTheTalentsAndSpeciesLinks()
    {
        var viewModel = CreateViewModel(new FakeCatalogApi());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Equal(
            [
                new NavigationItem("Talents", FakeCatalogApi.TalentsHref, NavigationScreen.TalentCatalog),
                new NavigationItem("Species and character types", FakeCatalogApi.SpeciesHref, NavigationScreen.CharacterCategories)
            ],
            viewModel.NavigationItems);
    }

    [Fact]
    public async Task OpeningTheSpeciesLinkShowsBothLists()
    {
        var api = new FakeCatalogApi();
        api.AddSpecies("Vulcan");
        api.AddCharacterType("Pilot");
        var viewModel = CreateViewModel(api);
        await viewModel.ConnectCommand.ExecuteAsync();

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[1];

        Assert.Equal(
            new { IsOpen = true, IsTalentsOpen = false, Species = "Vulcan", CharacterTypes = "Pilot" },
            new
            {
                IsOpen = viewModel.IsCharacterCategoriesOpen,
                IsTalentsOpen = viewModel.IsTalentCatalogOpen,
                Species = string.Join(',', viewModel.CharacterCategories!.Species.Entries.Select(entry => entry.Name)),
                CharacterTypes = string.Join(',', viewModel.CharacterCategories.CharacterTypes.Entries.Select(entry => entry.Name))
            });
    }

    [Fact]
    public async Task OpeningTheTalentsLinkShowsTheTalentsScreen()
    {
        var api = new FakeCatalogApi();
        api.AddTalent("Medicine");
        var viewModel = await OpenCatalogAsync(api);

        Assert.Equal(
            new { IsOpen = true, IsSummaryVisible = false, Talents = "Medicine" },
            new
            {
                IsOpen = viewModel.IsTalentCatalogOpen,
                IsSummaryVisible = viewModel.IsResourceSummaryVisible,
                Talents = string.Join(',', viewModel.TalentCatalog!.Talents.Select(talent => talent.Name))
            });
    }

    [Fact]
    public async Task ExpiredSessionInTheTalentsScreenSignsOut()
    {
        var api = new FakeCatalogApi();
        api.AddTalent("Medicine");
        var viewModel = await OpenCatalogAsync(api);
        await viewModel.SignInCommand.ExecuteAsync();
        api.GetFailure = new ManagementApiException("errors.unauthorized", HttpStatusCode.Unauthorized);

        viewModel.TalentCatalog!.ShowArchivedTalents = true;

        Assert.Equal(
            new { IsAuthenticated = false, IsOpen = false, Status = "Sign in to continue." },
            new { viewModel.IsAuthenticated, IsOpen = viewModel.IsTalentCatalogOpen, Status = viewModel.StatusMessage });
    }

    [Fact]
    public async Task LanguageChangeReachesTheTalentsScreen()
    {
        var viewModel = await OpenCatalogAsync(new FakeCatalogApi());

        viewModel.Locale = "it";

        Assert.Equal("Attitudini", viewModel.TalentCatalog!.TalentsHeading);
    }

    [Fact]
    public async Task AFailedTalentsLoadClearsTheSelectionSoItCanBeRetried()
    {
        var api = new FakeCatalogApi();
        var viewModel = CreateViewModel(api);
        await viewModel.ConnectCommand.ExecuteAsync();
        api.GetFailure = new HttpRequestException();

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.Null(viewModel.SelectedNavigationItem);
    }

    [Fact]
    public async Task ConnectingAgainClosesTheTalentsScreen()
    {
        var viewModel = await OpenCatalogAsync(new FakeCatalogApi());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.False(viewModel.IsTalentCatalogOpen);
    }

    private static async Task<MainWindowViewModel> OpenCatalogAsync(FakeCatalogApi api)
    {
        var viewModel = CreateViewModel(api);
        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        return viewModel;
    }

    private static MainWindowViewModel CreateViewModel(FakeCatalogApi api) =>
        new(api, new NullSettingsStore(), new JsonLocalizer(), new FakeCatalogDialogs(), new FakeNetworkDialogs(), new FakePlayerDialogs(),
            new FakeCardTemplateDialogs(), new FakeLarpEventDialogs(), new FakeMessageDialogs(), new FakeNewsDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Items.FakeItemDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Substances.FakeSubstanceDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Datapads.FakeDatapadDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeConditionDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeEventPrintDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeAdministratorAccountDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeDeviceDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeGameSettingsDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeWorkbenchProductDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeHackingPlugDialogs(), new ManagementSettings());
}
