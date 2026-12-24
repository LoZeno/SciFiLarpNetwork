using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.ViewModels.Substances;
using SciFiLarpNetwork.Management.ViewModels.Substances;
using SciFiLarpNetwork.Management.Views.Substances;

namespace SciFiLarpNetwork.Management.Tests.Views;

public sealed class SubstanceWindowTests
{
    [Fact]
    public Task NewSubstanceOpensTheSubstanceDialogOverTheOwner() => AvaloniaUi.Run(async () =>
    {
        var owner = ShowOwner();
        var screen = await LoadedScreenAsync(new FakeSubstanceApi(), owner);

        var dialog = await OpenAsync(owner, screen.NewCommand.ExecuteAsync());

        Assert.Equal((typeof(SubstanceEditorWindow), "New substance"), dialog);
    });

    [Fact]
    public Task SavingTheSubstanceDialogClosesIt() => AvaloniaUi.Run(async () =>
    {
        var owner = ShowOwner();
        var api = new FakeSubstanceApi();
        api.AddType("Serum", "medicine");
        api.AddRarity("Rare");
        var screen = await LoadedScreenAsync(api, owner);
        var running = screen.NewCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        var editor = (SubstanceEditorViewModel)owner.OwnedWindows.Single().DataContext!;
        editor.Name = "Antidote";
        editor.SelectedType = editor.Types[0];
        editor.SelectedUseMode = editor.UseModes[0];
        editor.EfficacyText = "3";

        await editor.SaveCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        await running;

        Assert.Empty(owner.OwnedWindows);
    });

    [Fact]
    public Task AddIngredientOpensTheIngredientDialog() => AvaloniaUi.Run(async () =>
    {
        var owner = ShowOwner();
        var api = new FakeSubstanceApi();
        api.AddSubstance("Antidote");
        var screen = await LoadedScreenAsync(api, owner);
        screen.SelectedSubstance = screen.Substances[0];
        Dispatcher.UIThread.RunJobs();

        var dialog = await OpenAsync(owner, screen.AddIngredientCommand.ExecuteAsync());

        Assert.Equal((typeof(SubstanceIngredientEditorWindow), "Add ingredient"), dialog);
    });

    [Fact]
    public Task NewSubstanceIngredientDialogOpensOverTheSubstanceDialog() => AvaloniaUi.Run(async () =>
    {
        var owner = ShowOwner();
        var api = new FakeSubstanceApi();
        api.AddType("Serum", "medicine");
        var screen = await LoadedScreenAsync(api, owner);
        var newRunning = screen.NewCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        var substanceWindow = owner.OwnedWindows.Single();
        var editor = (SubstanceEditorViewModel)substanceWindow.DataContext!;
        editor.SelectedType = editor.Types[0];

        var running = editor.AddIngredientCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        var ingredientWindow = substanceWindow.OwnedWindows.Single();
        var result = (ingredientWindow.GetType(), ingredientWindow.Title);
        ingredientWindow.Close();
        await running;
        substanceWindow.Close();
        Dispatcher.UIThread.RunJobs();
        await newRunning;

        Assert.Equal((typeof(SubstanceIngredientEditorWindow), "Add ingredient"), result);
    });

    [Fact]
    public Task ManagingTypesOpensTheTypeWindow() => AvaloniaUi.Run(async () =>
    {
        var owner = ShowOwner();
        var screen = await LoadedScreenAsync(new FakeSubstanceApi(), owner);

        var dialog = await OpenAsync(owner, screen.ManageTypesCommand.ExecuteAsync());

        Assert.Equal((typeof(SubstanceTypeCatalogWindow), "Substance types"), dialog);
    });

    [Fact]
    public Task NewTypeOpensTheTypeDialogOverTheCatalog() => AvaloniaUi.Run(async () =>
    {
        var owner = ShowOwner();
        var screen = await LoadedScreenAsync(new FakeSubstanceApi(), owner);
        var catalogRunning = screen.ManageTypesCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        var catalogWindow = owner.OwnedWindows.Single();
        var catalog = (SubstanceTypeCatalogViewModel)catalogWindow.DataContext!;

        var running = catalog.NewCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        var typeWindow = catalogWindow.OwnedWindows.Single();
        var result = (typeWindow.GetType(), typeWindow.Title);
        typeWindow.Close();
        await running;
        catalog.CloseCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        await catalogRunning;

        Assert.Equal((typeof(SubstanceTypeEditorWindow), "New substance type"), result);
    });

    [Fact]
    public Task RenamingATypeWarnsThatTheNameIsPrintedOutside() => AvaloniaUi.Run(async () =>
    {
        var owner = ShowOwner();
        var api = new FakeSubstanceApi();
        api.AddType("Nerve agent", "toxin");
        var screen = await LoadedScreenAsync(api, owner);
        var catalogRunning = screen.ManageTypesCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        var catalogWindow = owner.OwnedWindows.Single();
        var catalog = (SubstanceTypeCatalogViewModel)catalogWindow.DataContext!;
        catalog.SelectedEntry = catalog.Entries[0];

        var running = catalog.RenameCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        var typeWindow = catalogWindow.OwnedWindows.Single();
        var texts = typeWindow.GetVisualDescendants().OfType<TextBlock>()
            .Where(block => block.IsEffectivelyVisible).Select(block => block.Text).ToArray();
        typeWindow.Close();
        await running;
        catalog.CloseCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        await catalogRunning;

        Assert.Contains(
            "Printed on the outside of the default card, where everyone can read it. Choose a name that does not give away the role.",
            texts);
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

    private static async Task<SubstanceScreenViewModel> LoadedScreenAsync(FakeSubstanceApi api, Window owner)
    {
        var screen = new SubstanceScreenViewModel(api, new JsonLocalizer(), new WindowSubstanceDialogService(() => owner),
            "http://localhost:5000/api", "en", FakeSubstanceApi.SubstancesHref);
        await screen.LoadAsync();
        return screen;
    }

    private static Window ShowOwner()
    {
        var owner = new Window();
        owner.Show();
        return owner;
    }
}
