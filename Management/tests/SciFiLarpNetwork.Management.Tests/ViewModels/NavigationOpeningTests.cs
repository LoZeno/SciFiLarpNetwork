using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;
using System.Text.Json;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Players;
using NSubstitute;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;
using SciFiLarpNetwork.Management.ViewModels;

namespace SciFiLarpNetwork.Management.Tests.ViewModels;

public sealed class NavigationOpeningTests
{
    private static readonly NavigationItem News = new("News", "/api/v1/news");
    private static readonly NavigationItem Messages = new("Messages", "/api/v1/messages");

    [Fact]
    public void SelectingAnotherEntryWhileOneIsOpeningShowsTheNewerEntry()
    {
        var api = CreateApi();
        var heldNews = Hold(api, News.Href);
        var viewModel = CreateViewModel(api);
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[1];

        heldNews.SetResult(Titled("News"));

        Assert.Equal("Messages", viewModel.ResourceTitle);
    }

    [Fact]
    public void AFailedOpenClearsTheSelection()
    {
        var api = CreateApi();
        FailNext(api, News.Href, new HttpRequestException());
        var viewModel = CreateViewModel(api);

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.Null(viewModel.SelectedNavigationItem);
    }

    [Fact]
    public void SelectingAFailedEntryAgainRetriesIt()
    {
        var api = CreateApi();
        FailNext(api, News.Href, new HttpRequestException());
        var viewModel = CreateViewModel(api);
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.Equal("News", viewModel.ResourceTitle);
    }

    [Fact]
    public void AnOlderOpenThatFailsLateDoesNotReportItsError()
    {
        var api = CreateApi();
        var heldNews = Hold(api, News.Href);
        var viewModel = CreateViewModel(api);
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[1];

        heldNews.SetException(new HttpRequestException());

        Assert.Equal("API connection established", viewModel.StatusMessage);
    }

    [Fact]
    public async Task OpeningAnEntryKeepsSignOutAvailable()
    {
        var api = CreateApi();
        var viewModel = await CreateConnectedViewModelAsync(api);
        Hold(api, News.Href);

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.True(viewModel.SignOutCommand.CanExecute(null));
    }

    [Fact]
    public async Task OpeningAnEntryKeepsConnectAvailable()
    {
        var api = CreateApi();
        var viewModel = await CreateConnectedViewModelAsync(api);
        Hold(api, News.Href);

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];

        Assert.True(viewModel.ConnectCommand.CanExecute(null));
    }

    [Fact]
    public async Task OpeningAnEntryNeverShowsAnotherStatus()
    {
        var api = CreateApi();
        var viewModel = await CreateConnectedViewModelAsync(api);
        var heldNews = Hold(api, News.Href);
        var shown = new List<string>();
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainWindowViewModel.StatusMessage))
            {
                shown.Add(viewModel.StatusMessage);
            }
        };

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        heldNews.SetResult(Titled("News"));

        Assert.DoesNotContain(shown, status => status != "API connection established");
    }

    [Fact]
    public async Task AnOpenStillLoadingWhenSigningOutShowsNothing()
    {
        var api = CreateApi();
        var viewModel = await CreateConnectedViewModelAsync(api);
        var heldNews = Hold(api, News.Href);
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        await viewModel.SignOutCommand.ExecuteAsync();

        heldNews.SetResult(Titled("News"));

        Assert.Equal("Network workspace", viewModel.ResourceTitle);
    }

    private static async Task<MainWindowViewModel> CreateConnectedViewModelAsync(IManagementApiClient api)
    {
        var viewModel = CreateViewModel(api);
        await viewModel.SignInCommand.ExecuteAsync();
        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.NavigationItems.Add(News);
        viewModel.NavigationItems.Add(Messages);
        return viewModel;
    }

    private static MainWindowViewModel CreateViewModel(IManagementApiClient api)
    {
        var viewModel = new MainWindowViewModel(
            api,
            new NullSettingsStore(),
            new JsonLocalizer(),
            new FakeCatalogDialogs(),
            new FakeNetworkDialogs(),
            new FakePlayerDialogs(),
            new FakeCardTemplateDialogs(),
            new FakeLarpEventDialogs(),
            new FakeMessageDialogs(), new FakeNewsDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Items.FakeItemDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Substances.FakeSubstanceDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Datapads.FakeDatapadDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeConditionDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeEventPrintDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeAdministratorAccountDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeDeviceDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeGameSettingsDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeWorkbenchProductDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeHackingPlugDialogs(),
            new ManagementSettings());
        viewModel.NavigationItems.Add(News);
        viewModel.NavigationItems.Add(Messages);
        return viewModel;
    }

    private static SirenEntity Titled(string title) =>
        new() { Class = ["resource"], Properties = JsonSerializer.SerializeToElement(new { title }) };

    private static IManagementApiClient CreateApi()
    {
        var api = ManagementApiSubstitute.Create();
        api.GetResourceAsync(default!, default!, default!)
            .ReturnsForAnyArgs(call => PageAt(call.ArgAt<string>(1)));
        api.SignInAsync(default!, default!, default!, default!)
            .ReturnsForAnyArgs(call => new ManagementSession(call.ArgAt<string>(1), "administrator", DateTimeOffset.UtcNow.AddHours(1)));
        api.RenewSessionAsync(default!, default!)
            .ReturnsForAnyArgs(_ => new ManagementSession("operator", "administrator", DateTimeOffset.UtcNow.AddHours(1)));
        api.DiscoverAsync(default!, default!).ReturnsForAnyArgs(new ApiDiscovery(Titled("Administration"), []));
        api.SubmitActionAsync(default!, default!, default, default!).ReturnsForAnyArgs(Titled("Done"));
        return api;
    }

    private static TaskCompletionSource<SirenEntity> Hold(IManagementApiClient api, string href)
    {
        var held = new TaskCompletionSource<SirenEntity>();
        ReturnOnceFor(api, href, held.Task);
        return held;
    }

    private static void FailNext(IManagementApiClient api, string href, Exception failure) =>
        ReturnOnceFor(api, href, Task.FromException<SirenEntity>(failure));

    private static void ReturnOnceFor(IManagementApiClient api, string href, Task<SirenEntity> first) =>
        api.GetResourceAsync(Arg.Any<string>(), href, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(first, Task.FromResult(PageAt(href)));

    private static SirenEntity PageAt(string href) => Titled(href == News.Href ? "News" : "Messages");
}
