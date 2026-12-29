using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.ViewModels.Datapads;
using SciFiLarpNetwork.Management.ViewModels.ContentTrees;
using SciFiLarpNetwork.Management.ViewModels.Datapads;
using SciFiLarpNetwork.Management.Views.ContentBodies;
using SciFiLarpNetwork.Management.Views.Datapads;

namespace SciFiLarpNetwork.Management.Tests.Views;

public sealed class DatapadWindowTests
{
    [Fact]
    public Task NewDatapadOpensTheDatapadDialogOverTheOwner() => AvaloniaUi.Run(async () =>
    {
        var owner = ShowOwner();
        var screen = await LoadedScreenAsync(new FakeDatapadApi(), new WindowDatapadDialogService(() => owner));

        var dialog = await OpenAsync(owner, screen.NewCommand.ExecuteAsync());

        Assert.Equal((typeof(DatapadEditorWindow), "New datapad"), dialog);
    });

    [Fact]
    public Task TheDialogOffersReadOnlyFirstAndReadWrite() => AvaloniaUi.Run(async () =>
    {
        var owner = ShowOwner();
        var screen = await LoadedScreenAsync(new FakeDatapadApi(), new WindowDatapadDialogService(() => owner));
        var running = screen.NewCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        var dialog = owner.OwnedWindows.Single();

        var choices = dialog.GetVisualDescendants().OfType<RadioButton>().Select(choice => (choice.Content, choice.IsChecked)).ToArray();
        dialog.Close();
        Dispatcher.UIThread.RunJobs();
        await running;

        Assert.Equal([("Read-only", (bool?)true), ("Read-write", (bool?)false)], choices);
    });

    [Fact]
    public Task AddFolderOpensTheFolderDialog() => AvaloniaUi.Run(async () =>
    {
        var owner = ShowOwner();
        var api = new FakeDatapadApi();
        api.AddDatapad("Captain's log");
        var screen = await LoadedScreenAsync(api, new WindowDatapadDialogService(() => owner));
        Select(screen);

        var dialog = await OpenAsync(owner, screen.AddFolderCommand.ExecuteAsync());

        Assert.Equal((typeof(DatapadFolderEditorWindow), "Add folder"), dialog);
    });

    [Fact]
    public Task AddFileOpensTheFileDialogWithTheSharedTextEditor() => AvaloniaUi.Run(async () =>
    {
        var owner = ShowOwner();
        var api = new FakeDatapadApi();
        api.AddDatapad("Captain's log");
        var screen = await LoadedScreenAsync(api, new WindowDatapadDialogService(() => owner));
        Select(screen);
        var running = screen.AddFileCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        var dialog = owner.OwnedWindows.Single();

        var result = (dialog.GetType(), dialog.Title, dialog.GetVisualDescendants().OfType<ContentBodyEditorView>().Count());
        dialog.Close();
        Dispatcher.UIThread.RunJobs();
        await running;

        Assert.Equal((typeof(DatapadFileEditorWindow), "Add file", 1), result);
    });

    [Fact]
    public Task OpeningAFolderInTheTreeIsRememberedThroughAChange() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        api.AddFile(datapad, "Entry", api.AddFolder(datapad, "Logs"));
        var dialogs = new FakeDatapadDialogs
        {
            OnFolderEditor = async editor =>
            {
                editor.Name = "Crew";
                editor.PlaceIn(null);
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);
        var window = ShowScreen(screen);
        Select(screen);
        Dispatcher.UIThread.RunJobs();

        TreeItem(window, "Logs").IsExpanded = true;
        Dispatcher.UIThread.RunJobs();
        await screen.AddFolderCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();

        Assert.Equal((true, true, "Crew"), (TreeItem(window, "Logs").IsExpanded, Node(screen, "Logs").IsExpanded,
            screen.SelectedNode?.Entry.Name));
        window.Close();
    });

    [Fact]
    public Task ChangingTheOrderKeepsTheItemSelectedInTheTree() => AvaloniaUi.Run(async () =>
    {
        var api = new FakeDatapadApi();
        var datapad = api.AddDatapad("Captain's log");
        api.AddFile(datapad, "Zulu");
        api.AddFile(datapad, "Alpha");
        var screen = await LoadedScreenAsync(api, new FakeDatapadDialogs());
        var window = ShowScreen(screen);
        Select(screen);
        Dispatcher.UIThread.RunJobs();
        var tree = window.GetVisualDescendants().OfType<TreeView>().Single();
        tree.SelectedItem = Node(screen, "Zulu");
        Dispatcher.UIThread.RunJobs();

        screen.SelectedSort = screen.SortChoices.Single(choice => choice.Sort == ContentTreeSort.CreatedAt);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(("Zulu", "Zulu", true), (screen.SelectedNode?.Entry.Name, (tree.SelectedItem as ContentTreeNode)?.Entry.Name,
            screen.HasNodePreview));
        window.Close();
    });

    private static async Task<(Type, string?)> OpenAsync(Window owner, Task running)
    {
        Dispatcher.UIThread.RunJobs();
        var dialog = owner.OwnedWindows.Single();
        var result = (dialog.GetType(), dialog.Title);
        dialog.Close();
        Dispatcher.UIThread.RunJobs();
        await running;
        return result;
    }

    private static async Task<DatapadScreenViewModel> LoadedScreenAsync(FakeDatapadApi api, IDatapadDialogService dialogs)
    {
        var screen = new DatapadScreenViewModel(api, new JsonLocalizer(), dialogs, "http://localhost:5000/api", "en",
            FakeDatapadApi.DatapadsHref);
        await screen.LoadAsync();
        return screen;
    }

    /// <summary>Clicks the first row. A shown list adds the row to the print selection itself; a hidden one does not.</summary>
    private static void Select(DatapadScreenViewModel screen)
    {
        screen.SelectedDatapad = screen.Datapads[0];
        Dispatcher.UIThread.RunJobs();
        if (!screen.SelectedDatapads.Contains(screen.Datapads[0]))
        {
            screen.SelectedDatapads.Add(screen.Datapads[0]);
        }
    }

    private static Window ShowScreen(DatapadScreenViewModel screen)
    {
        var window = new Window { Width = 1280, Height = 900, Content = new DatapadScreenView { DataContext = screen } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    private static TreeViewItem TreeItem(Window window, string name) =>
        window.GetVisualDescendants().OfType<TreeViewItem>().Single(item => item.DataContext is ContentTreeNode node && node.Entry.Name == name);

    private static ContentTreeNode Node(DatapadScreenViewModel screen, string name)
    {
        var pending = new Stack<ContentTreeNode>(screen.TreeRoots);
        while (pending.TryPop(out var node))
        {
            if (node.Entry.Name == name)
            {
                return node;
            }

            foreach (var child in node.Children)
            {
                pending.Push(child);
            }
        }

        throw new InvalidOperationException($"The tree shows no item named {name}.");
    }

    private static Window ShowOwner()
    {
        var owner = new Window();
        owner.Show();
        return owner;
    }
}
