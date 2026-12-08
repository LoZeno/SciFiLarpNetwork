using Avalonia.Controls;
using Avalonia.Threading;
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
}
