using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;
using SciFiLarpNetwork.Management.Tests.ViewModels.Datapads;
using SciFiLarpNetwork.Management.Tests.ViewModels.HackingLog;
using SciFiLarpNetwork.Management.Tests.ViewModels.Items;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;
using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using SciFiLarpNetwork.Management.Tests.ViewModels.Players;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.Tests.ViewModels.Substances;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.HackingLog;
using SciFiLarpNetwork.Management.Views.HackingLog;

namespace SciFiLarpNetwork.Management.Tests.Views;

/// <summary>A control clears its selection while its list is refilled, so keeping it is checked with real controls.</summary>
public sealed class HackingLogWindowTests
{
    [Fact]
    public Task LiveUpdateKeepsTheEntrySelected() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeHackingLogApi();
        api.Add("Old");
        var (window, screen, view) = await ShowAsync(api);
        var list = view.FindControl<ListBox>("EntryList")!;
        list.SelectedIndex = 0;
        api.Add("New");

        await api.AnnounceAsync();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal((1, "Datapad: Old"), (list.SelectedIndex, screen.SelectedEntry?.Target));
        window.Close();
    });

    [Fact]
    public Task LiveUpdateKeepsEveryFilterChosen() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeHackingLogApi();
        var (window, _, view) = await ShowAsync(api);
        string[] names = ["EventBox", "DayBox", "NetworkBox", "KindBox", "ActorBox"];
        var boxes = names.Select(name => view.FindControl<ComboBox>(name)!).ToArray();
        foreach (var box in boxes)
        {
            box.SelectedIndex = 1;
            Dispatcher.UIThread.RunJobs();
        }

        api.Add("New");
        await api.AnnounceAsync();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal([1, 1, 1, 1, 1], boxes.Select(box => box.SelectedIndex));
        window.Close();
    });

    [Fact]
    public Task ChangingTheLanguageKeepsEveryFilterChosen() => AvaloniaUi.Run(async () =>
    {
        var (window, screen, view) = await ShowAsync(new FakeHackingLogApi());
        var kind = view.FindControl<ComboBox>("KindBox")!;
        kind.SelectedIndex = 2;
        Dispatcher.UIThread.RunJobs();

        screen.Locale = "it";
        Dispatcher.UIThread.RunJobs();

        Assert.Equal("Sfida vinta", (kind.SelectedItem as HackingLogOption<string>)?.DisplayName);
        window.Close();
    });

    [Fact]
    public Task DatapadScreenOpensTheLogOfTheSelectedDatapad() => AvaloniaUi.Run(async () =>
    {
        var log = new FakeHackingLogApi();
        var api = new FakeDatapadApi { HackingLog = log };
        var datapad = api.AddDatapad("Captain's log");
        log.Add(new FakeHackingLogEntry("Captain's log") { DatapadId = datapad.Id });
        log.Add("Another pad");
        var window = await ConnectAsync(api);
        window.SelectedNavigationItem = window.NavigationItems.Single(item => item.Screen == NavigationScreen.Datapads);
        window.Datapads!.SelectedDatapad = window.Datapads.Datapads[0];

        await window.Datapads.ShowInHackingLogCommand.ExecuteAsync();

        Assert.Equal((NavigationScreen.HackingLog, "Datapad: Captain's log"),
            (window.SelectedNavigationItem?.Screen, window.HackingLog?.Entries.Single().Target));
    });

    [Fact]
    public Task LogOpenedFromTheNavigationAfterwardsShowsEveryEntry() => AvaloniaUi.Run(async () =>
    {
        var log = new FakeHackingLogApi();
        log.Add("Another pad");
        var api = new FakeDatapadApi { HackingLog = log };
        api.AddDatapad("Captain's log");
        var window = await ConnectAsync(api);
        var datapads = window.NavigationItems.Single(item => item.Screen == NavigationScreen.Datapads);
        window.SelectedNavigationItem = datapads;
        window.Datapads!.SelectedDatapad = window.Datapads.Datapads[0];
        await window.Datapads.ShowInHackingLogCommand.ExecuteAsync();
        window.SelectedNavigationItem = datapads;

        window.SelectedNavigationItem = window.NavigationItems.Single(item => item.Screen == NavigationScreen.HackingLog);

        Assert.Equal((1, false), (window.HackingLog?.Entries.Count, window.HackingLog?.HasFilterNote));
    });

    private static async Task<(Window Window, HackingLogScreenViewModel Screen, HackingLogScreenView View)> ShowAsync(FakeHackingLogApi api)
    {
        var screen = new HackingLogScreenViewModel(api, new JsonLocalizer(), "http://localhost/api", "en", FakeHackingLogApi.LogHref);
        await screen.LoadAsync();
        screen.CharacterSearch = "Kira";
        await screen.FindCharactersCommand.ExecuteAsync();
        var view = new HackingLogScreenView();
        var window = new Window { Width = 1080, Height = 720, DataContext = screen, Content = view };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return (window, screen, view);
    }

    private static async Task<MainWindowViewModel> ConnectAsync(FakeDatapadApi api)
    {
        var window = new MainWindowViewModel(api, new NullSettingsStore(), new JsonLocalizer(), new FakeCatalogDialogs(),
            new FakeNetworkDialogs(), new FakePlayerDialogs(), new FakeCardTemplateDialogs(), new FakeLarpEventDialogs(),
            new FakeMessageDialogs(), new FakeNewsDialogs(), new FakeItemDialogs(), new FakeSubstanceDialogs(),
            new FakeDatapadDialogs(), new FakeConditionDialogs(), new FakeEventPrintDialogs(),
            new FakeAdministratorAccountDialogs(), new FakeDeviceDialogs(), new FakeGameSettingsDialogs(),
            new FakeWorkbenchProductDialogs(), new FakeHackingPlugDialogs(), new ManagementSettings());
        await window.ConnectCommand.ExecuteAsync();
        return window;
    }
}
