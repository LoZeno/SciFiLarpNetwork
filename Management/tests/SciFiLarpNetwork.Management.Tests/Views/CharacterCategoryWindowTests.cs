using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.ViewModels.CharacterCategories;
using SciFiLarpNetwork.Management.Views.CharacterCategories;
using SciFiLarpNetwork.Management.Views.Skills;

namespace SciFiLarpNetwork.Management.Tests.Views;

public sealed class CharacterCategoryWindowTests
{
    [Fact]
    public Task NewCharacterTypeOpensItsDialogOverTheOwner() => AvaloniaUi.Run(async () =>
    {
        var owner = new Window();
        owner.Show();
        var screen = new CharacterCategoryScreenViewModel(new FakeCatalogApi(), new JsonLocalizer(),
            new WindowCatalogDialogService(() => owner), "http://localhost:5000/api", "en", FakeCatalogApi.SpeciesHref);
        await screen.LoadAsync();

        var running = screen.CharacterTypes.NewCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        var dialog = owner.OwnedWindows.Single();
        var title = dialog.Title;
        ((CharacterCategoryEditorViewModel)dialog.DataContext!).CancelCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        await running;

        Assert.Equal(
            new { Type = typeof(CharacterCategoryEditorWindow), Title = (string?)"New character type", Open = 0 },
            new { Type = dialog.GetType(), Title = title, Open = owner.OwnedWindows.Count });
    });

    [Fact]
    public Task SaveStaysInsideASmallSpeciesDialogWithManyBaselineSkills() => AvaloniaUi.Run(async () =>
    {
        const double SmallHeight = 420;
        var api = new FakeCatalogApi();
        var species = api.AddSpecies("Vulcan");
        species.BaselineSkills = [.. Enumerable.Range(1, 12).Select(index => (api.AddSkill($"Skill {index}").Id, 1))];
        var owner = new Window();
        owner.Show();
        var screen = new CharacterCategoryScreenViewModel(api, new JsonLocalizer(),
            new WindowCatalogDialogService(() => owner), "http://localhost:5000/api", "en", FakeCatalogApi.SpeciesHref);
        await screen.LoadAsync();
        screen.Species.SelectedEntry = screen.Species.Entries.Single();

        var running = screen.Species.EditCommand.ExecuteAsync();
        Dispatcher.UIThread.RunJobs();
        var dialog = owner.OwnedWindows.Single();
        dialog.Height = SmallHeight;
        Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();
        var save = dialog.GetVisualDescendants().OfType<Button>().Single(button => button.IsDefault);
        var saveBottom = save.TranslatePoint(new Point(0, save.Bounds.Height), dialog)!.Value.Y;
        ((CharacterCategoryEditorViewModel)dialog.DataContext!).CancelCommand.Execute(null);
        Dispatcher.UIThread.RunJobs();
        await running;

        Assert.InRange(saveBottom, 0, SmallHeight);
    });
}
