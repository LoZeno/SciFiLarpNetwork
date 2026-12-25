using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.Conditions;
using SciFiLarpNetwork.Management.Views.Conditions;

namespace SciFiLarpNetwork.Management.Tests.Views;

public sealed class ConditionWindowTests
{
    [Fact]
    public Task SaveStaysInsideASmallDialogWithManySampleCodes() => AvaloniaUi.Run(() =>
    {
        const double SmallHeight = 420;
        var editor = new ConditionEditorViewModel(new JsonLocalizer(), "en", "conditions.editCondition",
            _ => Task.FromResult(true));
        for (var index = 10; index < 30; index++)
        {
            editor.NewSampleCode = $"XK{index}";
            editor.AddSampleCodeCommand.Execute(null);
        }

        var dialog = new ConditionEditorWindow { DataContext = editor, Height = SmallHeight };
        dialog.Show();
        Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();
        var save = dialog.GetVisualDescendants().OfType<Button>().Single(button => button.IsDefault);
        var saveBottom = save.TranslatePoint(new Point(0, save.Bounds.Height), dialog)!.Value.Y;
        dialog.Close();

        Assert.InRange(saveBottom, 0, SmallHeight);
        return Task.CompletedTask;
    });
}
