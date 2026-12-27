using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;
using SciFiLarpNetwork.Management.Tests.ViewModels.Datapads;
using SciFiLarpNetwork.Management.Tests.ViewModels.EventPrints;
using SciFiLarpNetwork.Management.Tests.ViewModels.Items;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;
using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using SciFiLarpNetwork.Management.Tests.ViewModels.Players;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.Tests.ViewModels.Substances;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.Views;
using SciFiLarpNetwork.Management.Views.EventPrints;

namespace SciFiLarpNetwork.Management.Tests.Views;

/// <summary>The event printing screen in the real window, where its list controls write their selection back.</summary>
public sealed class EventPrintWindowTests
{
    private static readonly string[] FailedPrint =
    [
        "Items: failed. The network service is unavailable", "Ingredients: nothing to print", "Substances: nothing to print",
        "Datapads: nothing to print", "Retry: True"
    ];

    [Fact]
    public Task RefreshKeepsThePrintResultsAndRetry() => AvaloniaUi.Run(async () =>
    {
        var (viewModel, window) = await FailedPrintAsync();

        await viewModel.EventPrints!.RefreshCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal<string>(FailedPrint, [.. viewModel.EventPrints.PrintResults, $"Retry: {viewModel.EventPrints.CanRetry}"]);
        window.Close();
    });

    [Fact]
    public Task VisitToAnotherScreenKeepsThePrintResultsAndRetry() => AvaloniaUi.Run(async () =>
    {
        var (viewModel, window) = await FailedPrintAsync();

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        Dispatcher.UIThread.RunJobs();
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[1];
        Dispatcher.UIThread.RunJobs();

        Assert.Equal<string>(FailedPrint, [.. viewModel.EventPrints!.PrintResults, $"Retry: {viewModel.EventPrints.CanRetry}"]);
        window.Close();
    });

    [Fact]
    public Task SearchingAgainKeepsTheSubjectShownAndTheCopiesTyped() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        (decimal? Copies, bool SubjectShown) after = default;
        var dialogs = new FakeEventPrintDialogs
        {
            OnEntryEditor = async editor =>
            {
                var window = new EventPrintEntryEditorWindow(editor);
                window.Show();
                editor.SelectedKind = editor.Kinds[0];
                await editor.SearchCommand.ExecuteAsync();
                editor.SelectedSubject = editor.Subjects[0];
                editor.Copies = 10;
                Dispatcher.UIThread.RunJobs();

                await editor.SearchCommand.ExecuteAsync();
                Dispatcher.UIThread.RunJobs();
                var subjects = window.GetVisualDescendants().OfType<ListBox>().Single(list => list.ItemsSource == editor.Subjects);
                after = (editor.Copies, Equals(subjects.SelectedItem, editor.SelectedSubject) && editor.SelectedSubject is not null);
                window.Close();
            }
        };
        var screen = await EventPrintScreenViewModelTests.LoadedScreenAsync(api, dialogs);
        await EventPrintScreenViewModelTests.SelectEventAsync(screen, 0);

        await screen.AddCommand.ExecuteAsync();

        Assert.Equal((10m, true), after);
    });

    private static async Task<(MainWindowViewModel ViewModel, MainWindow Window)> FailedPrintAsync()
    {
        var api = new FakeEventPrintApi();
        var larpEvent = api.AddEvent("Fort weekend");
        FakeEventPrintApi.Put(larpEvent, api.AddSubject("item", "Medkit"), 3);
        api.PrintFailures["items"] = new Queue<Exception>([new HttpRequestException("Lost")]);
        var viewModel = new MainWindowViewModel(api, new NullSettingsStore(), new JsonLocalizer(), new FakeCatalogDialogs(),
            new FakeNetworkDialogs(), new FakePlayerDialogs(), new FakeCardTemplateDialogs(), new FakeLarpEventDialogs(),
            new FakeMessageDialogs(), new FakeNewsDialogs(), new FakeItemDialogs(), new FakeSubstanceDialogs(), new FakeDatapadDialogs(),
            new FakeConditionDialogs(), new FakeEventPrintDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeAdministratorAccountDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeDeviceDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeGameSettingsDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeWorkbenchProductDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeHackingPlugDialogs(), new ManagementSettings());
        var window = new MainWindow(viewModel);
        window.Show();
        await viewModel.ConnectCommand.ExecuteAsync();
        viewModel.SelectedNavigationItem = viewModel.NavigationItems[1];
        Dispatcher.UIThread.RunJobs();
        viewModel.EventPrints!.SelectedEvent = viewModel.EventPrints.Events[0];
        Dispatcher.UIThread.RunJobs();
        await viewModel.EventPrints.PrintCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        return (viewModel, window);
    }
}
