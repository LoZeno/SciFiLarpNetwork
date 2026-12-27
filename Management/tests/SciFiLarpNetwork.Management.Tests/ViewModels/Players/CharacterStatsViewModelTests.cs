using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;
using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.Players;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Players;

public sealed class CharacterStatsViewModelTests
{
    private const string ApiBaseUrl = "http://localhost/api";

    [Fact]
    public async Task ConnectOffersTheStatsScreen()
    {
        var viewModel = CreateMainWindow(new FakePlayerApi());

        await viewModel.ConnectCommand.ExecuteAsync();

        Assert.Contains(new NavigationItem("Character stats", FakePlayerApi.StatsHref, NavigationScreen.CharacterStats), viewModel.NavigationItems);
    }

    [Fact]
    public async Task SelectingTheStatsEntryShowsTheStats()
    {
        var api = new FakePlayerApi();
        api.AddStat("Rank", "number");
        var viewModel = CreateMainWindow(api);
        await viewModel.ConnectCommand.ExecuteAsync();

        viewModel.SelectedNavigationItem = viewModel.NavigationItems.Single(item => item.Screen == NavigationScreen.CharacterStats);

        Assert.Equal(
            new { IsOpen = true, Stats = "Rank (Number)" },
            new { IsOpen = viewModel.IsCharacterStatsOpen, Stats = string.Join(',', viewModel.CharacterStats!.Stats.Select(stat => stat.DisplayName)) });
    }

    [Fact]
    public async Task StatsAreListedWithTheirType()
    {
        var api = new FakePlayerApi();
        api.AddStat("Rank", "number");
        api.AddStat("Teaching", "text");

        var stats = await LoadedAsync(api);

        Assert.Equal(["Rank (Number)", "Teaching (Text)"], stats.Stats.Select(stat => stat.DisplayName));
    }

    [Fact]
    public async Task SelectedStatIsRenamed()
    {
        var api = new FakePlayerApi();
        api.AddStat("Rank", "number");
        var stats = await LoadedAsync(api);
        stats.SelectedStat = stats.Stats[0];
        stats.NewName = "Grade";

        await stats.RenameCommand.ExecuteAsync();

        Assert.Equal(new Submission("rename-character-stat", """{"version":1,"name":"Grade"}"""), api.Submissions.Single());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnlyAdministratorsCanChangeStats(bool canWrite)
    {
        var api = new FakePlayerApi { CanWrite = canWrite };
        api.AddStat("Rank", "number");

        var stats = await LoadedAsync(api);

        Assert.Equal(canWrite, stats.CanWrite);
    }

    [Fact]
    public async Task LoadingReadsNoSingleStat()
    {
        var api = new FakePlayerApi();
        api.AddStat("Rank", "number");

        await LoadedAsync(api);

        Assert.DoesNotContain(api.Gets, href => href.StartsWith($"{FakePlayerApi.StatsHref}/", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ItalianLabelsAreFeminine()
    {
        var api = new FakePlayerApi();
        api.AddStat("Rank", "number", isArchived: true);
        var stats = await LoadedAsync(api, "it");

        stats.ShowArchived = true;

        Assert.Equal(
            new { ShowArchived = "Mostra archiviate", Archived = true },
            new { ShowArchived = stats.ShowArchivedLabel, Archived = stats.Stats.Single().DisplayName.EndsWith("(Archiviata)", StringComparison.Ordinal) });
    }

    private static async Task<CharacterStatsViewModel> LoadedAsync(FakePlayerApi api, string locale = "en")
    {
        var stats = new CharacterStatsViewModel(api, new JsonLocalizer(), new FakePlayerDialogs(), ApiBaseUrl, locale, FakePlayerApi.StatsHref);
        await stats.LoadAsync();
        return stats;
    }

    private static MainWindowViewModel CreateMainWindow(FakePlayerApi api) =>
        new(api, new NullSettingsStore(), new JsonLocalizer(), new FakeCatalogDialogs(), new FakeNetworkDialogs(), new FakePlayerDialogs(),
            new FakeCardTemplateDialogs(), new FakeLarpEventDialogs(), new FakeMessageDialogs(), new FakeNewsDialogs(),
            new SciFiLarpNetwork.Management.Tests.ViewModels.Items.FakeItemDialogs(),
            new SciFiLarpNetwork.Management.Tests.ViewModels.Substances.FakeSubstanceDialogs(),
            new SciFiLarpNetwork.Management.Tests.ViewModels.Datapads.FakeDatapadDialogs(), new FakeConditionDialogs(),
            new FakeEventPrintDialogs(), new FakeAdministratorAccountDialogs(), new FakeDeviceDialogs(), new FakeGameSettingsDialogs(), new FakeWorkbenchProductDialogs(), new FakeHackingPlugDialogs(), new ManagementSettings());
}
